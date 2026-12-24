// VFXFinal · WP-12 · contrato v1
namespace DaVinci.VFXFinal.Catalog
{
    /// <summary>Categoría de la consigna a la que responde un efecto (define el color de la banda de la ficha).</summary>
    public enum EffectCategory
    {
        ShaderOpaco,
        ShaderTransparente,
        ShaderEleccion,
        PostProceso,
        Particulas,
        Complejo,
        Extra,
    }

    /// <summary>Método de construcción del efecto. Los nombres coinciden con los del seed (plan, 7.1).</summary>
    public enum EffectMethod
    {
        ShaderGraphLit,
        ShaderGraphUnlit,
        ShaderGraphDecal,
        FullscreenShaderGraph,
        VfxGraph,
        Shuriken,
        Compuesto,
    }

    /// <summary>Respuesta de un chequeo de la consigna: No = 0, Yes = 1, NA = 2 (no aplica).</summary>
    public enum TriState
    {
        No = 0,
        Yes = 1,
        NA = 2,
    }

    /// <summary>Qué mueve las variables dinámicas del efecto.</summary>
    public enum DynamicDriver
    {
        Ninguno,
        Codigo,
        Animacion,
        CodigoYAnimacion,
    }

    /// <summary>Tipo de estación del showcase donde se muestra el efecto.</summary>
    public enum StationKind
    {
        Tarima,
        Arena,
        Monitor,
    }
}
