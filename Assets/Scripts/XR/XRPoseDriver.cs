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
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Drives this transform's local pose from a tracked OpenXR device: the head (HMD centre eye) or the pointing (aim)
/// or grip pose of a controller. Updated in Update and just before rendering to minimise latency.
/// </summary>
public class XRPoseDriver : MonoBehaviour
{
    public enum Target
    {
        Head,
        LeftHandAim,
        RightHandAim,
        LeftHandGrip,
        RightHandGrip
    }

    public Target target = Target.Head;

    private InputAction _position;
    private InputAction _rotation;

    private InputAction _tracked;

    private void OnEnable()
    {
        string positionPath, rotationPath, handPath;
        switch (target)
        {
            case Target.LeftHandAim:
                positionPath = "<XRController>{LeftHand}/pointerPosition";
                rotationPath = "<XRController>{LeftHand}/pointerRotation";
                handPath = "<XRController>{LeftHand}/isTracked";
                break;
            case Target.RightHandAim:
                positionPath = "<XRController>{RightHand}/pointerPosition";
                rotationPath = "<XRController>{RightHand}/pointerRotation";
                handPath = "<XRController>{RightHand}/isTracked";
                break;
            case Target.LeftHandGrip:
                positionPath = "<XRController>{LeftHand}/devicePosition";
                rotationPath = "<XRController>{LeftHand}/deviceRotation";
                handPath = "<XRController>{LeftHand}/isTracked";
                break;
            case Target.RightHandGrip:
                positionPath = "<XRController>{RightHand}/devicePosition";
                rotationPath = "<XRController>{RightHand}/deviceRotation";
                handPath = "<XRController>{RightHand}/isTracked";
                break;
            default:
                positionPath = "<XRHMD>/centerEyePosition";
                rotationPath = "<XRHMD>/centerEyeRotation";
                handPath = null;
                break;
        }

        _position = new InputAction("position", InputActionType.Value, positionPath, expectedControlType: "Vector3");
        _rotation = new InputAction("rotation", InputActionType.Value, rotationPath, expectedControlType: "Quaternion");
        _position.Enable();
        _rotation.Enable();
        if (handPath != null)
        {
            _tracked = new InputAction("tracked", InputActionType.Value, handPath);
            _tracked.Enable();
        }

        Application.onBeforeRender += ApplyPoseBeforeRender;
    }

    private void OnDisable()
    {
        Application.onBeforeRender -= ApplyPoseBeforeRender;
        _position?.Disable();
        _rotation?.Disable();
        _tracked?.Disable();
        _position?.Dispose();
        _rotation?.Dispose();
        _tracked?.Dispose();
        _position = null;
        _rotation = null;
        _tracked = null;
    }

    private void Update()
    {
        // On some runtimes hand devices only report as tracked just before rendering; in Update an untracked device
        // reports a stale pose, which would make the transform flicker, so keep the last tracked pose instead
        if (_tracked != null && _tracked.activeControl != null && _tracked.ReadValue<float>() < 0.5f)
        {
            return;
        }

        ApplyPose();
    }

    private void ApplyPoseBeforeRender()
    {
        ApplyPose();
    }

    private void ApplyPose()
    {
        if (_position == null || _position.activeControl == null || _rotation.activeControl == null)
        {
            return;
        }

        transform.localPosition = _position.ReadValue<Vector3>();
        transform.localRotation = _rotation.ReadValue<Quaternion>();
    }
}
