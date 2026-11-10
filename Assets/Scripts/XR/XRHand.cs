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

/// <summary>A tracked controller in the VR rig, exposing its input actions.</summary>
public class XRHand : MonoBehaviour
{
    public XRHandSource handType = XRHandSource.LeftHand;

    public XRButtonAction uiInteractAction => XRInput.GetAction("InteractUI");

    public XRButtonAction grabGripAction => XRInput.GetAction("GrabGrip");

    public XRButtonAction grabPinchAction => XRInput.GetAction("GrabPinch");

    public void Vibrate(float durationSeconds, float amplitude)
    {
        XRInput.Vibrate(handType, durationSeconds, amplitude);
    }
}
