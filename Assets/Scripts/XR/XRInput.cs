/*
 * iDaVIE (immersive Data Visualisation Interactive Explorer)
 * Copyright (C) 2024 IDIA, INAF-OACT
 *
 * This file is part of the iDaVIE project.
 *
 * iDaVIE is free software: you can redistribute it and/or modify it under the terms 
 * of the GNU Lesser General Public License (LGPL) as published by the Free Software 
 * Foundation, either version 3 of the License, or (at your option) any later version.
 *
 * iDaVIE is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY; 
 * without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR 
 * PURPOSE. See the GNU Lesser General Public License for more details.
 *
 * You should have received a copy of the GNU Lesser General Public License along with 
 * iDaVIE in the LICENSE file. If not, see <https://www.gnu.org/licenses/>.
 *
 * Additional information and disclaimers regarding liability and third-party 
 * components can be found in the DISCLAIMER and NOTICE files included with this project.
 *
 */
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.InputSystem.XR.Haptics;
using UnityEngine.XR.Management;

/// <summary>
/// Central registry of VR input actions, backed by the Unity Input System and OpenXR. Provides the named actions
/// used throughout the application (InteractUI, GrabGrip, GrabPinch, QuickMenu, MenuUp/Down/Left/Right), haptics and
/// shutdown of the XR subsystems. Interaction profiles (Oculus Touch, Index, Vive, WMR, ...) are mapped onto these
/// actions by their common controller usages.
/// </summary>
public static class XRInput
{
    private const float DpadPress = 0.6f;
    private const float DpadRelease = 0.4f;
    private const float PinchPress = 0.85f;
    private const float PinchRelease = 0.6f;
    private const float GraspPress = 0.95f;
    private const float GraspRelease = 0.75f;

    private enum Gesture
    {
        None,
        Pinch,
        Grasp
    }

    // Hand-tracking gesture state per hand (0 = left, 1 = right); a pinch and a grasp are never active together
    private static readonly bool[] PinchActive = new bool[2];
    private static readonly bool[] GraspActive = new bool[2];
    private static readonly bool[] PointActive = new bool[2];
    private static readonly bool[] HandTracked = new bool[2];
    private static readonly bool[] FingersCurled = new bool[2];
    private static readonly bool[] PointingPose = new bool[2];
    private static InputAction[] _pinchValue, _graspValue, _pointerTracked;

    private static Dictionary<string, XRButtonAction> _buttonActions;
    private static InputAction[] _buttonInputs; // indexed by [action * 2 + hand]
    private static InputAction _leftStick, _rightStick;

    public static XRButtonAction GetAction(string name)
    {
        EnsureInitialised();
        if (!_buttonActions.TryGetValue(name, out var action))
        {
            throw new ArgumentException($"Unknown XR action '{name}'", nameof(name));
        }

        return action;
    }

    /// <summary>Plays a haptic impulse on the given controller; does nothing if it is unavailable or lacks haptics.</summary>
    public static void Vibrate(XRHandSource source, float durationSeconds, float amplitude)
    {
        var sources = source == XRHandSource.Any
            ? new[] {XRHandSource.LeftHand, XRHandSource.RightHand}
            : new[] {source};
        foreach (var hand in sources)
        {
            var device = hand == XRHandSource.LeftHand ? XRController.leftHand : XRController.rightHand;
            if (device is XRControllerWithRumble rumble)
            {
                rumble.SendImpulse(Mathf.Clamp01(amplitude), durationSeconds);
            }
        }
    }

    /// <summary>Stops and deinitialises the active XR loader, if any. Call before quitting the application.</summary>
    public static void Shutdown()
    {
        var manager = XRGeneralSettings.Instance != null ? XRGeneralSettings.Instance.Manager : null;
        if (manager == null || !manager.isInitializationComplete)
        {
            return;
        }

        manager.StopSubsystems();
        manager.DeinitializeLoader();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _buttonActions = null;
        _buttonInputs = null;
        _leftStick = null;
        _rightStick = null;
        _pinchValue = null;
        _pointerTracked = null;
        _graspValue = null;
        System.Array.Clear(PinchActive, 0, 2);
        System.Array.Clear(GraspActive, 0, 2);
        System.Array.Clear(PointActive, 0, 2);
        System.Array.Clear(HandTracked, 0, 2);
    }

    // Created up front rather than lazily, because actions may be requested from MonoBehaviour field initialisers,
    // where creating GameObjects is not allowed
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CreateDriver()
    {
        var driver = new GameObject("XRInputDriver") {hideFlags = HideFlags.HideAndDontSave};
        UnityEngine.Object.DontDestroyOnLoad(driver);
        driver.AddComponent<XRInputDriver>();
    }

    private static string[] Paths(string usageOrUsages)
    {
        var usages = usageOrUsages.Split(',');
        var paths = new List<string>();
        foreach (var hand in new[] {"LeftHand", "RightHand"})
        {
            foreach (var usage in usages)
            {
                paths.Add($"<XRController>{{{hand}}}/{{{usage}}}");
            }
        }

        return paths.ToArray();
    }

    private static void EnsureInitialised()
    {
        if (_buttonActions != null)
        {
            return;
        }

        _buttonActions = new Dictionary<string, XRButtonAction>();
        var inputs = new List<InputAction>();

        XRButtonAction AddButton(string name, string[] leftUsages, string[] rightUsages, Gesture leftGesture, Gesture rightGesture)
        {
            var baseIndex = inputs.Count;
            foreach (var hand in new[] {"LeftHand", "RightHand"})
            {
                var input = new InputAction(name + hand, InputActionType.Button);
                foreach (var usage in hand == "LeftHand" ? leftUsages : rightUsages)
                {
                    input.AddBinding($"<XRController>{{{hand}}}/{{{usage}}}");
                }

                // The Khronos Simple controller (fallback profile) has no trigger; its select button stands in for it
                if (Array.IndexOf(hand == "LeftHand" ? leftUsages : rightUsages, "TriggerButton") >= 0)
                {
                    input.AddBinding($"<KHRSimpleController>{{{hand}}}/{{PrimaryButton}}");
                }

                input.Enable();
                inputs.Add(input);
            }

            var action = new XRButtonAction(name, (hand, _) =>
            {
                var index = hand == XRHandSource.LeftHand ? 0 : 1;
                var gesture = index == 0 ? leftGesture : rightGesture;
                var gestureActive = gesture == Gesture.Pinch ? PinchActive[index] : gesture == Gesture.Grasp && GraspActive[index];
                return gestureActive || inputs[baseIndex + index].IsPressed();
            });
            _buttonActions[name] = action;
            return action;
        }

        var trigger = new[] {"TriggerButton"};
        var grip = new[] {"GripButton"};
        var none = new string[0];
        AddButton("InteractUI", trigger, trigger, Gesture.Pinch, Gesture.Pinch);
        AddButton("GrabGrip", grip, grip, Gesture.Grasp, Gesture.Grasp);
        // Hand tracking has no face buttons: a left pinch opens the quick menu and a right pinch selects
        AddButton("GrabPinch", none, trigger, Gesture.None, Gesture.Pinch);
        AddButton("QuickMenu", trigger, none, Gesture.Pinch, Gesture.None);

        _pinchValue = new InputAction[2];
        _pointerTracked = new InputAction[2];
        _graspValue = new InputAction[2];
        for (var i = 0; i < 2; i++)
        {
            var hand = i == 0 ? "LeftHand" : "RightHand";
            _pinchValue[i] = new InputAction("PinchValue" + hand, InputActionType.Value, $"<XRController>{{{hand}}}/{{PinchValue}}");
            _graspValue[i] = new InputAction("GraspValue" + hand, InputActionType.Value, $"<XRController>{{{hand}}}/{{GraspValue}}");
            // The hand interaction profile's aim pose (/input/aim/pose) is only tracked while the hand is pointing
            _pointerTracked[i] = new InputAction("PointerTracked" + hand, InputActionType.Value, $"<XRController>{{{hand}}}/pointer/isTracked");
            _pointerTracked[i].Enable();
            _pinchValue[i].Enable();
            _graspValue[i].Enable();
        }
        _buttonInputs = inputs.ToArray();

        _leftStick = new InputAction("LeftStick", InputActionType.Value, "<XRController>{LeftHand}/{Primary2DAxis}");
        _rightStick = new InputAction("RightStick", InputActionType.Value, "<XRController>{RightHand}/{Primary2DAxis}");
        _leftStick.Enable();
        _rightStick.Enable();

        AddDpad("MenuUp", v => v.y > Mathf.Abs(v.x), v => v.y);
        AddDpad("MenuDown", v => -v.y > Mathf.Abs(v.x), v => -v.y);
        AddDpad("MenuRight", v => v.x > Mathf.Abs(v.y), v => v.x);
        AddDpad("MenuLeft", v => -v.x > Mathf.Abs(v.y), v => -v.x);

    }

    // Joystick direction as a button: dominant axis, with hysteresis so it does not flicker around the threshold
    private static void AddDpad(string name, Func<Vector2, bool> isDominant, Func<Vector2, float> magnitude)
    {
        _buttonActions[name] = new XRButtonAction(name, (hand, previous) =>
        {
            var stick = hand == XRHandSource.LeftHand ? _leftStick : _rightStick;
            var value = stick.ReadValue<Vector2>();
            var pushed = magnitude(value);
            return isDominant(value) && pushed > (previous ? DpadRelease : DpadPress);
        });
    }

    /// <summary>
    /// Whether a hand may point (laser pointer, poke): always true for controllers, but in hand tracking only while the
    /// pointing gesture is held.
    /// </summary>
    public static bool IsPointingAllowed(XRHandSource source)
    {
        if (source == XRHandSource.Any)
        {
            return IsPointingAllowed(XRHandSource.LeftHand) || IsPointingAllowed(XRHandSource.RightHand);
        }

        var index = source == XRHandSource.LeftHand ? 0 : 1;
        return !HandTracked[index] || PointActive[index];
    }

    // Set by XRHandVisuals, which samples the hand subsystem just before rendering: the runtime only reports the hands as
    // tracked in that update, so polling the subsystem during Update always reads them as untracked
    internal static void SetFingersCurled(bool left, bool curled)
    {
        FingersCurled[left ? 0 : 1] = curled;
    }

    private static readonly float[] _sampledPinch = new float[2];
    private static readonly float[] _sampledGrasp = new float[2];

    internal static void SetHandValues(bool left, float pinch, float grasp)
    {
        _sampledPinch[left ? 0 : 1] = pinch;
        _sampledGrasp[left ? 0 : 1] = grasp;
    }

    public static bool IsHandTracked(int handIndex)
    {
        return HandTracked[handIndex];
    }

    internal static void SetPointingPose(bool left, bool pointing)
    {
        PointingPose[left ? 0 : 1] = pointing;
    }

    internal static void SetHandTracked(bool left, bool tracked)
    {
        HandTracked[left ? 0 : 1] = tracked;
    }

    // A gesture that is already active blocks the other one until it is released; if both start together, the grasp wins
    // (a closing fist also brings the thumb and index finger together)
    private static void UpdateGestures()
    {
        for (var i = 0; i < 2; i++)
        {
            // In hand tracking the runtime's values are only valid just before rendering (see SampleHandValues); in Update
            // they read as zero, which would toggle the gestures every frame
            var pinch = HandTracked[i] ? _sampledPinch[i] : _pinchValue[i].ReadValue<float>();
            var grasp = HandTracked[i] ? _sampledGrasp[i] : _graspValue[i].ReadValue<float>();

            // Pointing is exclusive with grasping: it can't start while a grasp is held, and a grasp can't start while
            // pointing. A pinch (the click) doesn't end it, since bending the index finger would otherwise cancel it
            if (!HandTracked[i] || GraspActive[i])
            {
                PointActive[i] = false;
            }
            else if (!PinchActive[i])
            {
                PointActive[i] = PointingPose[i];
            }

            // In hand tracking a grasp also needs every finger curled in, however high the runtime's grasp value is
            var curledIn = !HandTracked[i] || FingersCurled[i];
            if (GraspActive[i])
            {
                GraspActive[i] = grasp > GraspRelease && curledIn;
                PinchActive[i] = false;
            }
            else if (PinchActive[i])
            {
                PinchActive[i] = pinch > PinchRelease;
            }
            else if (grasp > GraspPress && curledIn && !PointActive[i])
            {
                GraspActive[i] = true;
            }
            else if (pinch > PinchPress)
            {
                PinchActive[i] = true;
            }
        }
    }

    internal static void PollAll()
    {
        if (_buttonActions == null)
        {
            return;
        }

        UpdateGestures();
        foreach (var action in _buttonActions.Values)
        {
            action.Poll();
        }
    }
}
