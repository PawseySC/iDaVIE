using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using System.Collections.Generic;
using UnityEngine.XR.Hands;

/// <summary>
/// Renders what the user is holding: the XR Interaction Toolkit hand visual prefab (a skinned hand mesh driven by the
/// OpenXR hand-tracking joints) when hands are tracked, or the toolkit's controller model on the controller's grip pose
/// when a controller is tracked instead. Assigned on the Player prefab.
/// </summary>
public class XRHandVisuals : MonoBehaviour
{
    public Transform trackingSpace;
    public GameObject leftHandPrefab;
    public GameObject rightHandPrefab;
    public GameObject leftControllerPrefab;
    public GameObject rightControllerPrefab;
    public Material handMaterial;

    private class Side
    {
        public bool Left;
        public GameObject Hand;
        public GameObject Controller;
        public float LastControllerTime = -10f;
        public float LastHandTime = -10f;
        public XRHandTrackingEvents Events;
        public Renderer[] HandRenderers;
        public string LastState;
        public bool FingersCurled;
        public bool Pointing;
    }

    private const float HoldTime = 0.5f;
    private XRHandSubsystem _handSubsystem;
    private readonly Side[] _sides = {new Side {Left = true}, new Side {Left = false}};

    private void OnEnable()
    {
        Application.onBeforeRender += OnBeforeRender;
    }

    private void OnDisable()
    {
        Application.onBeforeRender -= OnBeforeRender;
    }

    // The OpenXR runtime only reports the hands as tracked in the before-render update, so that is where tracking is sampled
    private void OnBeforeRender()
    {
        if (_handSubsystem == null || !_handSubsystem.running)
        {
            return;
        }

        foreach (var side in _sides)
        {
            var hand = side.Left ? _handSubsystem.leftHand : _handSubsystem.rightHand;
            // Untracked reads are ignored rather than cleared: the before-render update can run more than once per frame, and
            // clearing on those reads made every gesture flicker. Values are cleared in Update once the hold time expires.
            if (hand.isTracked)
            {
                side.LastHandTime = Time.unscaledTime;
                side.FingersCurled = AllFingersCurled(hand, side.FingersCurled);
                side.Pointing = IsPointingPose(hand, side.Pointing);
                XRInput.SetFingersCurled(side.Left, side.FingersCurled);
                XRInput.SetHandValues(side.Left, PinchValue(hand), side.FingersCurled ? 1f : 0f);
                XRInput.SetPointingPose(side.Left, side.Pointing);
            }

            ApplyVisibility(side);
        }
    }

    // Fingertip distance from the wrist relative to the finger's proximal joint: about 1.8 for an extended finger and
    // 0.9 for a curled one. The thumb is ignored, since fists rest it in many positions.
    private const float CurledPress = 1.25f;
    private const float CurledRelease = 1.4f;

    private static float Extension(UnityEngine.XR.Hands.XRHand hand, XRHandJointID proximal, XRHandJointID tip)
    {
        if (!hand.GetJoint(XRHandJointID.Wrist).TryGetPose(out var wrist)
            || !hand.GetJoint(proximal).TryGetPose(out var proximalPose)
            || !hand.GetJoint(tip).TryGetPose(out var tipPose))
        {
            return 10f;
        }

        var baseDistance = Vector3.Distance(wrist.position, proximalPose.position);
        return baseDistance < 1e-4f ? 10f : Vector3.Distance(wrist.position, tipPose.position) / baseDistance;
    }

    private static bool AllFingersCurled(UnityEngine.XR.Hands.XRHand hand, bool wasCurled)
    {
        var limit = wasCurled ? CurledRelease : CurledPress;
        return Extension(hand, XRHandJointID.IndexProximal, XRHandJointID.IndexTip) < limit
               && Extension(hand, XRHandJointID.MiddleProximal, XRHandJointID.MiddleTip) < limit
               && Extension(hand, XRHandJointID.RingProximal, XRHandJointID.RingTip) < limit
               && Extension(hand, XRHandJointID.LittleProximal, XRHandJointID.LittleTip) < limit;
    }

    // 1 when the thumb and index fingertips touch, falling to 0 about 6 cm apart; the gesture thresholds in XRInput add hysteresis
    private static float PinchValue(UnityEngine.XR.Hands.XRHand hand)
    {
        if (!hand.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out var thumb)
            || !hand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out var index))
        {
            return 0f;
        }

        return Mathf.Clamp01(1f - (Vector3.Distance(thumb.position, index.position) - 0.012f) / 0.05f);
    }

    // Pointing ("gun") pose: index finger extended while the middle, ring and little fingers are curled; thumb ignored
    private static bool IsPointingPose(UnityEngine.XR.Hands.XRHand hand, bool wasPointing)
    {
        var indexLimit = wasPointing ? 1.3f : 1.5f;
        var curlLimit = wasPointing ? CurledRelease : CurledPress;
        return Extension(hand, XRHandJointID.IndexProximal, XRHandJointID.IndexTip) > indexLimit
               && Extension(hand, XRHandJointID.MiddleProximal, XRHandJointID.MiddleTip) < curlLimit
               && Extension(hand, XRHandJointID.RingProximal, XRHandJointID.RingTip) < curlLimit
               && Extension(hand, XRHandJointID.LittleProximal, XRHandJointID.LittleTip) < curlLimit;
    }

    private void Awake()
    {
        foreach (var side in _sides)
        {
            var handPrefab = side.Left ? leftHandPrefab : rightHandPrefab;
            if (handPrefab != null)
            {
                side.Hand = Instantiate(handPrefab, trackingSpace, false);
                ApplyHandMaterial(side.Hand);
                // Stays active so its tracking events keep running; only its renderers are toggled
                side.Events = side.Hand.GetComponentInChildren<XRHandTrackingEvents>(true);
                side.HandRenderers = side.Hand.GetComponentsInChildren<Renderer>(true);
            }

            var controllerPrefab = side.Left ? leftControllerPrefab : rightControllerPrefab;
            if (controllerPrefab != null)
            {
                var root = new GameObject((side.Left ? "Left" : "Right") + "ControllerModel");
                root.transform.SetParent(trackingSpace, false);
                var driver = root.AddComponent<XRPoseDriver>();
                driver.target = side.Left ? XRPoseDriver.Target.LeftHandGrip : XRPoseDriver.Target.RightHandGrip;
                Instantiate(controllerPrefab, root.transform, false);
                side.Controller = root;
                root.SetActive(false);
            }
        }
    }

    // The prefab's own materials are URP shader graphs (render purple here) plus a depth-only pass; use one plain material
    private void ApplyHandMaterial(GameObject hand)
    {
        if (handMaterial == null)
        {
            return;
        }

        // The demo prefab nests interactor affordances (pinch pointer, poke and ray visuals) that need XRI interactors;
        // without them they only add stray renderers and warnings, so keep just the hand mesh and its skeleton
        foreach (var child in hand.GetComponentsInChildren<Transform>(true))
        {
            if (child != null && child != hand.transform && child.name.Contains("Affordance"))
            {
                Destroy(child.gameObject);
            }
        }

        foreach (var renderer in hand.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            renderer.sharedMaterials = new[] {handMaterial};
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.updateWhenOffscreen = true;
            renderer.enabled = true;
        }

        // Visibility is debounced in Update; the toolkit's controller hides the mesh on every momentary tracking loss
        foreach (var meshController in hand.GetComponentsInChildren<XRHandMeshController>(true))
        {
            meshController.hideMeshWhenTrackingIsLost = false;
        }

        foreach (var events in hand.GetComponentsInChildren<XRHandTrackingEvents>(true))
        {
            events.updateType = XRHandTrackingEvents.UpdateTypes.BeforeRender;
        }
    }

    private void FindHandSubsystem()
    {
        if (_handSubsystem != null && _handSubsystem.running)
        {
            return;
        }

        var subsystems = new List<XRHandSubsystem>();
        SubsystemManager.GetSubsystems(subsystems);
        _handSubsystem = subsystems.Count > 0 ? subsystems[0] : null;
    }

    // Tracked hands take priority: while hand tracking is active the headset stops reporting controllers, but a stale
    // controller device can linger and would otherwise fight the hand visual. Each state is held briefly so momentary
    // tracking drop-outs don't make the models flicker.
    private void Update()
    {
        FindHandSubsystem();
        foreach (var side in _sides)
        {
            if (IsControllerTracked(side.Left))
            {
                side.LastControllerTime = Time.unscaledTime;
            }

            var handRecent = Time.unscaledTime - side.LastHandTime < HoldTime;
            var controllerShown = !handRecent && Time.unscaledTime - side.LastControllerTime < HoldTime;
            // With no controller either, show the hand anyway: the toolkit's own tracking events hide it when truly lost
            var handShown = handRecent;
            LogState(side, handRecent, controllerShown, handShown);
            ApplyVisibility(side);
            XRInput.SetHandTracked(side.Left, handShown);
            if (!handRecent)
            {
                side.FingersCurled = false;
                side.Pointing = false;
                XRInput.SetFingersCurled(side.Left, false);
                XRInput.SetHandValues(side.Left, 0f, 0f);
                XRInput.SetPointingPose(side.Left, false);
            }

            if (side.Controller != null)
            {
                side.Controller.SetActive(controllerShown);
            }
        }
    }
    private static void ApplyVisibility(Side side)
    {
        if (side.HandRenderers == null)
        {
            return;
        }

        var shown = Time.unscaledTime - side.LastHandTime < HoldTime;
        foreach (var renderer in side.HandRenderers)
        {
            if (renderer.enabled != shown)
            {
                renderer.enabled = shown;
            }
        }
    }

    // Logs only when the combined state changes, so a flickering state shows up as a burst of lines in Player.log
    private void LogState(Side side, bool handTracked, bool controllerShown, bool handShown)
    {
        var subsystem = _handSubsystem == null ? "none" : (_handSubsystem.running ? "running" : "stopped");
        var state = "hand subsystem=" + subsystem + " handTracked=" + handTracked + " controllerShown=" + controllerShown
                    + " handShown=" + handShown;
        if (state != side.LastState)
        {
            side.LastState = state;
            Debug.Log("XRHandVisuals " + (side.Left ? "left" : "right") + " t=" + Time.unscaledTime.ToString("F2") + ": " + state);
        }
    }

    private static bool IsControllerTracked(bool left)
    {
        var usage = left ? "LeftHand" : "RightHand";
        foreach (var device in InputSystem.devices)
        {
            // The hand-tracking interaction profile also appears as an XRController, so exclude it by layout
            if (device is XRController controller && HasUsage(controller, usage) && controller.isTracked.isPressed
                && controller.layout.IndexOf("Hand", System.StringComparison.OrdinalIgnoreCase) < 0)
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasUsage(InputDevice device, string usage)
    {
        foreach (var deviceUsage in device.usages)
        {
            if (deviceUsage == usage)
            {
                return true;
            }
        }

        return false;
    }
}