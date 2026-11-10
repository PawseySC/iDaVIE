using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// URP ignores Camera.stereoTargetEye and renders every camera without a target texture to the headset, so cameras
/// meant only for the desktop display (stereo target eye "None") would otherwise draw over the VR camera.
/// </summary>
public static class XRCameraFilter
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Register()
    {
        RenderPipelineManager.beginContextRendering -= OnBeginContextRendering;
        RenderPipelineManager.beginContextRendering += OnBeginContextRendering;
    }

    private static void OnBeginContextRendering(ScriptableRenderContext context, List<Camera> cameras)
    {
        foreach (var camera in cameras)
        {
            if (camera.cameraType != CameraType.Game || camera.stereoTargetEye != StereoTargetEyeMask.None)
            {
                continue;
            }

            var data = camera.GetUniversalAdditionalCameraData();
            if (data.allowXRRendering)
            {
                data.allowXRRendering = false;
            }
        }
    }
}
