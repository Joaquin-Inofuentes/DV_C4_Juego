# Editor/GraphAuthoring: por qué el assembly se llama `Unity.VisualEffectGraph.EditorTests`

Esta carpeta tiene su propio asmdef, `Unity.VisualEffectGraph.EditorTests.asmdef`, con:

- `name`: `Unity.VisualEffectGraph.EditorTests`
- `rootNamespace`: `DaVinci.VFXFinal.GraphAuthoring` (todo el código de acá usa ese namespace)
- `includePlatforms`: `["Editor"]` (no entra nunca en un build)

## El motivo

El DSL que arma Shader Graphs y VFX Graphs por código necesita tipos internos de los paquetes
(`GraphData`, `AbstractMaterialNode`, `GroupData`, el modelo de VFX, etc.). Esos tipos son `internal`.
Los dos paquetes, en su versión 14.0.8, le abren sus internos a un assembly con ese nombre exacto:

| Paquete | Archivo | Atributo |
|---|---|---|
| `com.unity.shadergraph@14.0.8` | `Editor/AssemblyInfo.cs` | `[assembly: InternalsVisibleTo("Unity.VisualEffectGraph.EditorTests")]` |
| `com.unity.visualeffectgraph@14.0.8` | `Editor/PackageInfo.cs` | `[assembly: InternalsVisibleTo("Unity.VisualEffectGraph.EditorTests")]` |

Ese nombre lo usan los tests internos de Unity, que no vienen con el paquete, así que en este proyecto no
existe otro assembly que se llame igual. Al ponerle ese nombre al nuestro, el compilador nos deja usar los
internos sin reflexión ni parches a los paquetes. Es el assembly "amigo".

## Lo que NO es

- **No es un assembly de tests.** No referencia NUnit, no define `UNITY_INCLUDE_TESTS` y no tiene tests. El
  nombre termina en `EditorTests` sólo por la regla de arriba.
- No es parte del build del juego: es sólo de editor.

## Reglas para quien escriba código acá

1. Namespace `DaVinci.VFXFinal.GraphAuthoring` (y subnamespaces).
2. Los tipos internos de Shader Graph o VFX Graph **no pueden aparecer en ninguna firma pública** del DSL.
   Lo público usa sólo tipos propios (`SgGraph`, `SgNode`, `VfxGraph`...) y tipos de UnityEngine (`Color`,
   `Vector4`, `Texture2D`, `Mesh`). Así el resto del proyecto (el assembly `DaVinci.VFXFinal.Editor`) usa el
   DSL sin enterarse de los internos.
3. Si se actualiza Shader Graph o VFX Graph, verificar primero que los dos `InternalsVisibleTo` sigan ahí.
4. No renombrar este asmdef ni crear otro con el mismo nombre (los asmdef son de WP-10).

Referencias del asmdef: `DaVinci.VFXFinal.Core`, `DaVinci.VFXFinal.Catalog`, `Unity.ShaderGraph.Editor`,
`Unity.VisualEffectGraph.Editor`, `Unity.VisualEffectGraph.Runtime`, `Unity.RenderPipelines.Core.Editor`,
`Unity.RenderPipelines.Universal.Editor`, `Unity.RenderPipelines.Universal.Runtime`.
