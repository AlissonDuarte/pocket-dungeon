using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        const int PondLayer = 4;
        const string PondMaterialKey = "swamp_puddle_water";
        static readonly int PondReflectionTexture = Shader.PropertyToID("Texture2D_28de85506601443d82b6148f21ccc69c");
        static readonly int PondReflectionEnabled = Shader.PropertyToID("Boolean_d3c978b0d14a4f66be175a9b89855be0");

        Camera swampReflectionCamera;
        RenderTexture swampReflectionTarget;
        double nextSwampReflection;

        void LateUpdate()
        {
            if (!captureMode) RefreshSwampReflection();
        }

        void RefreshSwampReflection(bool force = false)
        {
            if (mode != 1 || selectedBook != 1 || !hero || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null ||
                !materials.TryGetValue(PondMaterialKey, out var water)) return;

            double now = Time.realtimeSinceStartupAsDouble;
            if (!force && now < nextSwampReflection) return;
            nextSwampReflection = now + .10;

            if (!swampReflectionCamera)
            {
                var reflection = new GameObject("Reflexo das poças", typeof(Camera));
                reflection.transform.SetParent(world, false);
                swampReflectionCamera = reflection.GetComponent<Camera>();
                swampReflectionCamera.enabled = false;
                var cameraData = swampReflectionCamera.GetUniversalAdditionalCameraData();
                cameraData.renderPostProcessing = false;
                cameraData.renderShadows = false;
                cameraData.requiresColorOption = CameraOverrideOption.Off;
                cameraData.requiresDepthOption = CameraOverrideOption.Off;
                swampReflectionTarget = new RenderTexture(384, 216, 16) { name = "Reflexo das poças" };
                water.SetTexture(PondReflectionTexture, swampReflectionTarget);
                water.SetFloat(PondReflectionEnabled, 1f);
            }

            var camera = swampReflectionCamera;
            var source = view.transform;
            float waterHeight = board.Height(hero.position.x, hero.position.z) + .072f;
            Vector3 position = source.position;
            position.y = 2f * waterHeight - position.y;
            camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(
                Vector3.Reflect(source.forward, Vector3.up), Vector3.Reflect(source.up, Vector3.up)));
            camera.targetTexture = swampReflectionTarget;
            camera.cullingMask = view.cullingMask & ~((1 << PondLayer) | (1 << 5));
            camera.clearFlags = view.clearFlags;
            camera.backgroundColor = view.backgroundColor;
            camera.nearClipPlane = view.nearClipPlane;
            camera.farClipPlane = view.farClipPlane;
            camera.aspect = view.aspect;
            camera.fieldOfView = view.fieldOfView;

            // The water graph flips the reflected camera's screen X. Clip the room below the surface.
            Matrix4x4 worldToCamera = camera.worldToCameraMatrix;
            Vector3 clipPoint = worldToCamera.MultiplyPoint(new Vector3(position.x, waterHeight - .012f, position.z));
            Vector3 clipNormal = worldToCamera.MultiplyVector(Vector3.up).normalized;
            camera.ResetProjectionMatrix();
            camera.projectionMatrix = camera.CalculateObliqueMatrix(new Vector4(
                clipNormal.x, clipNormal.y, clipNormal.z, -Vector3.Dot(clipPoint, clipNormal)));
            camera.Render();
        }

        void ClearSwampReflection()
        {
            if (swampReflectionTarget)
            {
                if (materials.TryGetValue(PondMaterialKey, out var water))
                {
                    water.SetFloat(PondReflectionEnabled, 0f);
                    water.SetTexture(PondReflectionTexture, null);
                }
                swampReflectionTarget.Release();
                Destroy(swampReflectionTarget);
            }
            swampReflectionCamera = null;
            swampReflectionTarget = null;
            nextSwampReflection = 0;
        }
    }
}
