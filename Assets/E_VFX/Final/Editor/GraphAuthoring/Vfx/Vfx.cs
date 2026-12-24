// VFXFinal · WP-16 · contrato v1
using System;

namespace DaVinci.VFXFinal.GraphAuthoring
{
    /// <summary>Punto de entrada del DSL de VFX Graph (WP-16b). Rutas completas ("Assets/E_VFX/Final/VFXGraphs/...vfx").</summary>
    public static class Vfx
    {
        /// <summary>Grafo nuevo (o reemplazo del contenido de uno existente, conservando el .meta).</summary>
        public static VfxGraph NewGraph(string assetPath)
        {
            Check(assetPath);
            return new VfxGraph(assetPath);
        }

        /// <summary>Reporte de un .vfx ya importado.</summary>
        public static VfxReport Inspect(string assetPath)
        {
            Check(assetPath);
            return VfxInspector.Build(assetPath);
        }

        static void Check(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath) || !assetPath.StartsWith("Assets/", StringComparison.Ordinal) || !assetPath.EndsWith(".vfx", StringComparison.Ordinal))
                throw new ArgumentException("La ruta debe empezar con \"Assets/\" y terminar en \".vfx\": " + assetPath);
        }
    }
}
