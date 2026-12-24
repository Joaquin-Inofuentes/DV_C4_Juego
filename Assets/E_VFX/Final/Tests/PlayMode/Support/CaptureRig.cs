// VFXFinal · WP-14 · contrato v1
using System;
using System.IO;
using System.Reflection;
using DaVinci.VFXFinal.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace DaVinci.VFXFinal.Tests.PlayMode
{
    /// <summary>
    /// Cámara propia para capturar imágenes en los tests (plan, 10.2 y 14.4): URP con
    /// <c>UniversalAdditionalCameraData</c>, renderer <c>rendererIndex</c> si existe en el asset de URP activo (si no,
    /// el 0), profundidad y color opacos pedidos (<c>On</c>), y los componentes <see cref="CameraShaderGlobals"/> y
    /// <see cref="OutlineCameraSettings"/>. La cámara está apagada: sólo dibuja en <see cref="Capture"/>
    /// (<c>Camera.Render()</c> a una RenderTexture ARGB32 + <c>ReadPixels</c>).
    /// En el editor apaga la compilación asíncrona de shaders mientras vive (si no, la primera captura sale con el
    /// shader "cian" de espera) y la restaura en <see cref="Dispose"/>.
    /// </summary>
    public sealed class CaptureRig : IDisposable
    {
        private readonly GameObject _gameObject;
        private readonly RenderTexture _target;
        private readonly int _width;
        private readonly int _height;
        private bool _disposed;
#if UNITY_EDITOR
        private readonly bool _previousAsyncCompilation;
#endif

        public CaptureRig(int width = 960, int height = 540, int rendererIndex = 2)
        {
            _width = width > 0 ? width : 960;
            _height = height > 0 ? height : 540;

#if UNITY_EDITOR
            _previousAsyncCompilation = UnityEditor.ShaderUtil.allowAsyncCompilation;
            UnityEditor.ShaderUtil.allowAsyncCompilation = false;
#endif

            _gameObject = new GameObject("CaptureRig");
            Camera = _gameObject.AddComponent<Camera>();
            Camera.enabled = false;
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = new Color(0.1f, 0.1f, 0.1f, 1f);
            Camera.nearClipPlane = 0.05f;
            Camera.farClipPlane = 500f;
            Camera.fieldOfView = 50f;

            UniversalAdditionalCameraData data = Camera.GetUniversalAdditionalCameraData();
            RendererIndex = RendererExists(rendererIndex) ? rendererIndex : 0;
            data.SetRenderer(RendererIndex);
            data.requiresDepthOption = CameraOverrideOption.On;
            data.requiresColorOption = CameraOverrideOption.On;
            data.renderPostProcessing = false;

            Globals = _gameObject.AddComponent<CameraShaderGlobals>();
            Outline = _gameObject.AddComponent<OutlineCameraSettings>();

            _target = new RenderTexture(_width, _height, 24, RenderTextureFormat.ARGB32)
            {
                name = "CaptureRig",
                antiAliasing = 1,
            };
            _target.Create();
            Camera.targetTexture = _target;
        }

        public Camera Camera { get; }

        /// <summary>Renderer que quedó en uso (el pedido, o 0 si no existía).</summary>
        public int RendererIndex { get; }

        public CameraShaderGlobals Globals { get; }

        public OutlineCameraSettings Outline { get; }

        /// <summary>true si hay un pipeline de URP activo (si no, las capturas no tienen sentido: ignorar el test).</summary>
        public static bool UrpActive => GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset;

        /// <summary>Ubica la cámara en <paramref name="eye"/> mirando a <paramref name="target"/>.</summary>
        public void LookAt(Vector3 eye, Vector3 target, float fov = 50f)
        {
            Transform transform = Camera.transform;
            transform.position = eye;
            Vector3 forward = target - eye;
            transform.rotation = forward.sqrMagnitude > 1e-8f ? Quaternion.LookRotation(forward, Vector3.up) : Quaternion.identity;
            Camera.fieldOfView = fov;
        }

        /// <summary>
        /// INT-3: dibuja la cámara sin leer la imagen. En batch ninguna cámara dibuja sola y los VFX Graph sólo simulan
        /// en la GPU cuando una cámara los procesa: llamarlo en cada cuadro en que el VFX tiene que avanzar.
        /// </summary>
        public void Tick()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(CaptureRig));
            }

            Camera.Render();
        }

        /// <summary>Dibuja la cámara ya y devuelve la imagen (RGBA32, sin mipmaps). El llamador destruye la textura.</summary>
        public Texture2D Capture()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(CaptureRig));
            }

#if UNITY_EDITOR
            UnityEditor.ShaderUtil.allowAsyncCompilation = false;
#endif
            Camera.Render();

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = _target;
            var image = new Texture2D(_width, _height, TextureFormat.RGBA32, false, false) { name = "Captura" };
            image.ReadPixels(new Rect(0f, 0f, _width, _height), 0, 0, false);
            image.Apply(false, false);
            RenderTexture.active = previous;
            return image;
        }

        /// <summary>Guarda la textura como PNG (crea la carpeta si falta).</summary>
        public static void SavePng(Texture2D tex, string path)
        {
            if (tex == null)
            {
                throw new ArgumentNullException(nameof(tex));
            }

            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllBytes(path, tex.EncodeToPNG());
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (Camera != null)
            {
                Camera.targetTexture = null;
            }

            if (_target != null)
            {
                _target.Release();
                Object.DestroyImmediate(_target);
            }

            if (_gameObject != null)
            {
                Object.DestroyImmediate(_gameObject);
            }

#if UNITY_EDITOR
            UnityEditor.ShaderUtil.allowAsyncCompilation = _previousAsyncCompilation;
#endif
        }

        /// <summary>
        /// true si el asset de URP activo tiene un renderer en esa posición. URP 14 no expone la lista; se lee el campo
        /// serializado <c>m_RendererDataList</c> por reflexión (sólo en tests).
        /// </summary>
        private static bool RendererExists(int index)
        {
            if (index < 0 || !(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset))
            {
                return false;
            }

            FieldInfo field = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", BindingFlags.Instance | BindingFlags.NonPublic);
            if (!(field?.GetValue(asset) is ScriptableRendererData[] list))
            {
                return false;
            }

            return index < list.Length && list[index] != null;
        }
    }
}
