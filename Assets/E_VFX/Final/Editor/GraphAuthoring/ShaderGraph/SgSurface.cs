// VFXFinal · WP-16 · contrato v1
namespace DaVinci.VFXFinal.GraphAuthoring
{
    /// <summary>
    /// Opciones de superficie de un target Lit o Unlit de URP. Se usa dentro de <c>SgTarget.UrpLit(s =&gt; ...)</c>.
    /// Valores por defecto: opaco, una cara, sin alpha clip, ZTest LEqual, ZWrite Auto, proyecta sombras, sin VFX.
    /// </summary>
    public sealed class SgSurface
    {
        internal bool IsTransparent;
        internal SgBlend BlendMode = SgBlend.Alpha;
        internal bool IsAlphaClip;
        internal bool IsTwoSided;
        internal SgZTest DepthTest = SgZTest.LEqual;
        internal SgZWrite DepthWrite = SgZWrite.Auto;
        internal bool IsCastShadows = true;
        internal bool IsReceiveShadows = true;
        internal bool IsSupportVfx;

        public SgSurface Opaque() { IsTransparent = false; return this; }

        public SgSurface Transparent(SgBlend blend) { IsTransparent = true; BlendMode = blend; return this; }

        public SgSurface AlphaClip(bool on) { IsAlphaClip = on; return this; }

        public SgSurface TwoSided(bool on) { IsTwoSided = on; return this; }

        public SgSurface ZTest(SgZTest test) { DepthTest = test; return this; }

        public SgSurface ZWrite(SgZWrite write) { DepthWrite = write; return this; }

        public SgSurface CastShadows(bool on) { IsCastShadows = on; return this; }

        public SgSurface ReceiveShadows(bool on) { IsReceiveShadows = on; return this; }

        /// <summary>Activa "Support VFX Graph" (UniversalTarget.m_SupportVFX): el grafo se puede usar como salida de un VFX.</summary>
        public SgSurface SupportVfxGraph(bool on) { IsSupportVfx = on; return this; }

        internal string Describe()
        {
            return (IsTransparent ? "Transparente " + BlendMode : "Opaco")
                + (IsAlphaClip ? ", AlphaClip" : "")
                + (IsTwoSided ? ", DosCaras" : "")
                + ", ZTest " + DepthTest + ", ZWrite " + DepthWrite
                + (IsCastShadows ? "" : ", SinSombras")
                + (IsSupportVfx ? ", VFX" : "");
        }
    }
}
