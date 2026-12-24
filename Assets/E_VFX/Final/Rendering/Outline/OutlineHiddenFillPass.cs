// VFXFinal · WP-17 · contrato v1
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DaVinci.VFXFinal.Rendering
{
    /// <summary>
    /// P2 · Relleno de lo oculto. Una pasada por categoría, de mayor a menor prioridad (6 a 1), fijando antes
    /// <c>_VFX_OutlineColor</c>. ZTest Greater (sólo donde el objeto está tapado), ZWrite apagado; stencil Equal con
    /// referencia 0 sobre la máscara de lectura 0x0C (ni visible ni ya rellenado) e Invert sobre 0x04: cada píxel se
    /// pinta una sola vez y gana la categoría de mayor prioridad.
    /// </summary>
    internal sealed class OutlineHiddenFillPass : ScriptableRenderPass
    {
        private const byte ReadMask = SilhouetteOutlineFeature.StencilVisibleBit | SilhouetteOutlineFeature.StencilFilledBit;

        private readonly List<ShaderTagId> _tags = OutlinePassUtil.CreateShaderTags();
        private readonly ProfilingSampler _sampler = new ProfilingSampler("VFX Outline P2 Relleno");
        private FilteringSettings _filtering;
        private RenderStateBlock _state;
        private Material _material;
        private OutlineFrameData _data;

        public OutlineHiddenFillPass()
        {
            profilingSampler = _sampler;
            _filtering = new FilteringSettings(RenderQueueRange.all, layerMask: -1, renderingLayerMask: OutlineCameraSettings.AllCategoriesMask);
            _state = new RenderStateBlock(RenderStateMask.Depth | RenderStateMask.Stencil)
            {
                depthState = new DepthState(writeEnabled: false, compareFunction: CompareFunction.Greater),
                stencilReference = 0,
                stencilState = new StencilState(
                    enabled: true,
                    readMask: ReadMask,
                    writeMask: (byte)SilhouetteOutlineFeature.StencilFilledBit,
                    compareFunction: CompareFunction.Equal,
                    passOperation: StencilOp.Invert,
                    failOperation: StencilOp.Keep,
                    zFailOperation: StencilOp.Keep),
            };
        }

        public void Setup(RenderPassEvent passEvent, Material material, in OutlineFrameData data)
        {
            renderPassEvent = passEvent;
            _material = material;
            _data = data;
        }

        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
        {
            if (_material == null)
            {
                return;
            }

            CommandBuffer cmd = CommandBufferPool.Get();
            using (new ProfilingScope(cmd, _sampler))
            {
                OutlinePassUtil.BindCameraTargets(cmd, ref renderingData);
                DrawingSettings drawing = OutlinePassUtil.OverrideDrawing(this, _tags, ref renderingData, _material);
                for (int k = OutlineCameraSettings.CategoryCount; k >= 1; k--)
                {
                    cmd.SetGlobalVector(OutlineShaderIds.Color, OutlinePassUtil.ShaderColor(_data.CategoryColor(k)));   // INT-4: en lineal (OUT-5)
                    context.ExecuteCommandBuffer(cmd);
                    cmd.Clear();

                    _filtering.renderingLayerMask = OutlineCameraSettings.LayerMaskOf(k);
                    context.DrawRenderers(renderingData.cullResults, ref drawing, ref _filtering, ref _state);
                }
            }

            context.ExecuteCommandBuffer(cmd);
            CommandBufferPool.Release(cmd);
        }
    }
}
