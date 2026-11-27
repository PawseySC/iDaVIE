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
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

/// <summary>The VR rig root: references to the head camera and both hands, and floor-level tracking setup.</summary>
public class XRPlayer : MonoBehaviour
{
    public XRHand leftHand;
    public XRHand rightHand;
    public Transform hmdTransform;
    public Transform audioListener;

    public XRHand[] hands => new[] {leftHand, rightHand};

    private void Awake()
    {
        if (audioListener != null && hmdTransform != null)
        {
            // The listener follows the head, as it did with the SteamVR Player
            audioListener.SetParent(hmdTransform, false);
            audioListener.localPosition = Vector3.zero;
            audioListener.localRotation = Quaternion.identity;
        }
    }

    private IEnumerator Start()
    {
        // The XR input subsystem may not be running yet, so retry for a while
        var subsystems = new List<XRInputSubsystem>();
        for (var attempt = 0; attempt < 40; attempt++)
        {
            SubsystemManager.GetSubsystems(subsystems);
            var succeeded = false;
            foreach (var subsystem in subsystems)
            {
                succeeded |= subsystem.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
            }

            if (succeeded)
            {
                yield break;
            }

            yield return new WaitForSeconds(0.25f);
        }
    }
}
