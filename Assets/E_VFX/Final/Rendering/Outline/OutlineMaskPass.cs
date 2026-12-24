// VFXFinal · WP-17 · contrato v1
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DaVinci.VFXFinal.Rendering
{
    /// <summary>
    /// P3 · Máscara de silueta. Dibuja los objetivos en <c>_VFX_OutlineMask</c> (RGBA8, sin profundidad, sin MSAA,
    /// alto máximo <c>MaskMaxHeight</c>), limpia a 0, con ZTest Always y mezcla Max; una pasada por categoría
    /// fijando antes <c>_VFX_OutlineIndex</c>. El grafo escribe R = fundido por distancia y B = índice / 8, así que
    /// donde se superponen gana el índice mayor (la prioridad). No depende del orden.
    /// </summary>
    internal sealed class OutlineMaskPass : ScriptableRenderPass
    {
        private readonly List<ShaderTagId> _tags = OutlinePassUtil.CreateShaderTags();
        private readonly ProfilingSampler _sampler = new ProfilingSampler("VFX Outline P3 Mascara");
        private FilteringSettings _filtering;
        private RenderStateBlock _state;
        private Material _material;
        private RTHandle _mask;

        public OutlineMaskPass()
        {
            profilingSampler = _sampler;
            _filtering = new FilteringSettings(RenderQueueRange.all, layerMask: -1, renderingLayerMask: OutlineCameraSettings.AllCategoriesMask);
            _state = new RenderStateBlock(RenderStateMask.Depth | RenderStateMask.Blend)
            {
                depthState = new DepthState(writeEnabled: false, compareFunction: CompareFunction.Always),
                blendState = new BlendState(separateMRTBlend: false, alphaToMask: false)
                {
                    blendState0 = new RenderTargetBlendState(
                        writeMask: ColorWriteMask.All,
                        sourceColorBlendMode: BlendMode.One,
                        destinationColorBlendMode: BlendMode.One,
                        sourceAlphaBlendMode: BlendMode.One,
                        destinationAlphaBlendMode: BlendMode.One,
                        colorBlendOperation: BlendOp.Max,
                        alphaBlendOperation: BlendOp.Max),
                },
            };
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
                CoreUtils.SetRenderTarget(cmd, _mask, ClearFlag.Color, Color.clear);
                DrawingSettings drawing = OutlinePassUtil.OverrideDrawing(this, _tags, ref renderingData, _material);
                for (int k = 1; k <= OutlineCameraSettings.CategoryCount; k++)
                {
                    cmd.SetGlobalFloat(OutlineShaderIds.Index, k);
                    context.ExecuteCommandBuffer(cmd);
                    cmd.Clear();

                    _filtering.renderingLayerMask = OutlineCameraSettings.LayerMaskOf(k);
                    context.DrawRenderers(renderingData.cullResults, ref drawing, ref _filtering, ref _state);
                }

                // Nada posterior debe dibujar en la máscara por accidente: se vuelve a la cámara.
                OutlinePassUtil.BindCameraTargets(cmd, ref renderingData);
            }

            context.ExecuteCommandBuffer(cmd);
            CommandBufferPool.Release(cmd);
        }
    }
}
