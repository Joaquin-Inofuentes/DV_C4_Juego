// VFXFinal · WP-17 · contrato v1
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DaVinci.VFXFinal.Rendering
{
    /// <summary>
    /// P1 · Marca de lo visible. Dibuja todos los objetivos (las 6 categorías juntas) sobre color y profundidad de la
    /// cámara con ZTest LEqual, ZWrite apagado, offset -1/-1 y sin escribir color; el stencil escribe el bit 0x08
    /// donde el objeto se ve. También fija los globals de estilo del cuadro.
    /// </summary>
    internal sealed class OutlineMarkPass : ScriptableRenderPass
    {
        private readonly List<ShaderTagId> _tags = OutlinePassUtil.CreateShaderTags();
        private readonly ProfilingSampler _sampler = new ProfilingSampler("VFX Outline P1 Marca");
        private FilteringSettings _filtering;
        private RenderStateBlock _state;
        private Material _material;
        private OutlineFrameData _data;
        private Vector4 _texel;

        public OutlineMarkPass()
        {
            profilingSampler = _sampler;
            _filtering = new FilteringSettings(RenderQueueRange.all, layerMask: -1, renderingLayerMask: OutlineCameraSettings.AllCategoriesMask);
            _state = new RenderStateBlock(RenderStateMask.Depth | RenderStateMask.Stencil | RenderStateMask.Raster | RenderStateMask.Blend)
            {
                depthState = new DepthState(writeEnabled: false, compareFunction: CompareFunction.LessEqual),
                rasterState = new RasterState(cullingMode: CullMode.Back, offsetUnits: -1, offsetFactor: -1f),
                blendState = new BlendState(separateMRTBlend: false, alphaToMask: false) { blendState0 = new RenderTargetBlendState(writeMask: (ColorWriteMask)0) },
                stencilReference = SilhouetteOutlineFeature.StencilVisibleBit,
                stencilState = new StencilState(
                    enabled: true,
                    readMask: 0xFF,
                    writeMask: (byte)SilhouetteOutlineFeature.StencilVisibleBit,
                    compareFunction: CompareFunction.Always,
                    passOperation: StencilOp.Replace,
                    failOperation: StencilOp.Keep,
                    zFailOperation: StencilOp.Keep),
            };
        }

        public void Setup(RenderPassEvent passEvent, Material material, in OutlineFrameData data, Vector4 texel)
        {
            renderPassEvent = passEvent;
            _material = material;
            _data = data;
            _texel = texel;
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
                OutlinePassUtil.PushFrameGlobals(cmd, in _data, _texel);
                OutlinePassUtil.BindCameraTargets(cmd, ref renderingData);
                context.ExecuteCommandBuffer(cmd);
                cmd.Clear();

                DrawingSettings drawing = OutlinePassUtil.OverrideDrawing(this, _tags, ref renderingData, _material);
                context.DrawRenderers(renderingData.cullResults, ref drawing, ref _filtering, ref _state);
            }

            context.ExecuteCommandBuffer(cmd);
            CommandBufferPool.Release(cmd);
        }
    }
}
