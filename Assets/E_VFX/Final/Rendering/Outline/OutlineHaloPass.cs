// VFXFinal · WP-17 · contrato v1
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DaVinci.VFXFinal.Rendering
{
    /// <summary>
    /// P4 · Halo. Dibujo de pantalla completa (triángulo procedural, pasada 0 del Fullscreen Shader Graph) sobre el
    /// color de la cámara. El grafo lee <c>_VFX_OutlineMask</c> y los globals de grosor, pulso, fundido, relleno y
    /// paleta que fijó P1; la mezcla alfa la define el grafo.
    /// </summary>
    internal sealed class OutlineHaloPass : ScriptableRenderPass
    {
        private readonly ProfilingSampler _sampler = new ProfilingSampler("VFX Outline P4 Halo");
        private Material _material;
        private RTHandle _mask;

        public OutlineHaloPass()
        {
            profilingSampler = _sampler;
        }

        public void Setup(RenderPassEvent passEvent, Material material, RTHandle mask)
        {
            renderPassEvent = passEvent;
            _material = material;
            _mask = mask;
        }

        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
        {
            if (_material == null || _mask == null)
            {
                return;
            }

            CommandBuffer cmd = CommandBufferPool.Get();
            using (new ProfilingScope(cmd, _sampler))
            {
                cmd.SetGlobalTexture(OutlineShaderIds.Mask, _mask);
                OutlinePassUtil.BindCameraTargets(cmd, ref renderingData);
                CoreUtils.DrawFullScreen(cmd, _material, null, 0);
            }

            context.ExecuteCommandBuffer(cmd);
            CommandBufferPool.Release(cmd);
        }
    }
}
