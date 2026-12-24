// VFXFinal · WP-16 · contrato v1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.VFX;
using UnityEngine;
using UnityEngine.VFX;

namespace DaVinci.VFXFinal.GraphAuthoring
{
    /// <summary>
    /// Grafo de VFX en construcción (Anexo B 11.3). Se crea con <see cref="Vfx.NewGraph"/>; <see cref="Save"/> valida
    /// (todo sistema dentro de un grupo numerado, nombres de propiedades y eventos), acomoda, escribe el .vfx,
    /// lo reimporta (compila) y devuelve un <see cref="VfxReport"/>. Si el asset ya existía, se reemplaza su contenido
    /// y se conserva el .meta (GUID).
    /// </summary>
    public sealed class VfxGraph
    {
        internal const float ColumnWidth = 560f;
        internal const float ParameterOffset = 300f;

        internal readonly string AssetPath;
        internal readonly VisualEffectResource Resource;
        internal readonly VFXGraph Inner;
        internal readonly List<VfxSystem> Systems = new List<VfxSystem>();
        internal readonly List<VfxProperty> Properties = new List<VfxProperty>();
        internal readonly List<VfxEvent> EventList = new List<VfxEvent>();
        internal readonly List<(string title, VfxSystem[] systems)> GroupList = new List<(string, VfxSystem[])>();
        internal readonly List<(string title, string body, VfxSystem near)> StickyList = new List<(string, string, VfxSystem)>();
        internal readonly HashSet<string> ShaderGraphPaths = new HashSet<string>();
        bool saved;

        internal VfxGraph(string assetPath)
        {
            AssetPath = assetPath;
            EnsureFolder(Path.GetDirectoryName(assetPath)?.Replace('\\', '/'));
            Resource = VisualEffectResource.GetResourceAtPath(assetPath);
            if (Resource == null)
            {
                VisualEffectAssetEditorUtility.CreateNewAsset(assetPath);
                Resource = VisualEffectResource.GetResourceAtPath(assetPath);
            }
            if (Resource == null) throw new InvalidOperationException("No se pudo crear el VFX " + assetPath);
            Inner = Resource.GetOrCreateGraph();
            Inner.RemoveAllChildren();
            Inner.UIInfos.groupInfos = new VFXUI.GroupInfo[0];
            Inner.UIInfos.stickyNoteInfos = new VFXUI.StickyNoteInfo[0];
        }

        /// <summary>Propiedad expuesta (Blackboard). <paramref name="name"/> en PascalCase sin espacios ("FuerzaViento"):
        /// es el nombre que usa el código (<c>VisualEffect.SetFloat("FuerzaViento", ...)</c>).</summary>
        public VfxProperty Exposed(string name, VfxType type, object defaultValue, string tooltip)
        {
            if (Properties.Any(p => p.Name == name)) throw new InvalidOperationException("Propiedad repetida: " + name);
            var p = VfxInternals.CreateParameter(type, name, defaultValue, tooltip);
            Inner.AddChild(p);
            var prop = new VfxProperty(this, p, name, type);
            Properties.Add(prop);
            return prop;
        }

        /// <summary>Evento de entrada ("Disparar"). PascalCase sin espacios.</summary>
        public VfxEvent Event(string name)
        {
            var existing = EventList.FirstOrDefault(e => e.Name == name);
            if (existing != null) return existing;
            var ev = ScriptableObject.CreateInstance<VFXBasicEvent>();
            ev.SetSettingValue("eventName", name);
            Inner.AddChild(ev);
            var wrapped = new VfxEvent(ev, name);
            EventList.Add(wrapped);
            return wrapped;
        }

        /// <summary>Sistema de partículas: Initialize + Update enlazados (el Spawn se crea con SpawnBurst/SpawnRate).
        /// Bounds automáticos (simula aunque no se vea; usar <see cref="VfxSystem.Bounds"/> para fijarlos).</summary>
        public VfxSystem System(string name, int capacity, VfxSpace space)
        {
            if (Systems.Any(s => s.Name == name)) throw new InvalidOperationException("Sistema repetido: " + name);
            var s = new VfxSystem(this, name, capacity, space);
            Systems.Add(s);
            return s;
        }

        /// <summary>Grupo con título numerado ("1 · Chispas"). Los grupos se acomodan de izquierda a derecha en el orden declarado.</summary>
        public void Group(string numberedTitle, params VfxSystem[] systems)
        {
            GroupList.Add((numberedTitle, systems ?? new VfxSystem[0]));
        }

        /// <summary>Nota (sticky) encima del grupo que contiene a <paramref name="near"/>.</summary>
        public void Sticky(string title, string body, VfxSystem near)
        {
            StickyList.Add((title, body, near));
        }

        // ------------------------------------------------------------------ validación
        static readonly Regex Pascal = new Regex("^[A-Z][A-Za-z0-9]{2,31}$");

        internal List<string> Validate()
        {
            var problems = new List<string>();
            foreach (var p in Properties)
                if (!Pascal.IsMatch(p.Name)) problems.Add("Propiedad \"" + p.Name + "\": debe ser PascalCase sin espacios, 3–32 caracteres (ej. FuerzaViento).");
            foreach (var e in EventList)
                if (!Pascal.IsMatch(e.Name)) problems.Add("Evento \"" + e.Name + "\": debe ser PascalCase sin espacios (ej. Disparar).");
            foreach (var (title, systems) in GroupList)
            {
                var err = SgNaming.CheckGroupTitle(title);
                if (err != null) problems.Add("Grupo \"" + title + "\": " + err);
                if (systems.Length == 0) problems.Add("Grupo \"" + title + "\" vacío.");
            }
            foreach (var s in Systems)
            {
                int n = GroupList.Count(g => g.systems.Contains(s));
                if (n == 0) problems.Add("El sistema \"" + s.Name + "\" no está en ningún grupo (Group(\"1 · ...\", sistema)).");
                if (n > 1) problems.Add("El sistema \"" + s.Name + "\" está en más de un grupo.");
                if (s.Spawner == null) problems.Add("El sistema \"" + s.Name + "\" no tiene spawn (SpawnBurst o SpawnRate).");
                if (s.Outputs.Count == 0) problems.Add("El sistema \"" + s.Name + "\" no tiene salida (OutputQuad u OutputMesh).");
            }
            foreach (var (title, body, near) in StickyList)
            {
                if (near == null || !Systems.Contains(near)) problems.Add("Nota \"" + title + "\": falta el sistema de referencia.");
                if (string.IsNullOrWhiteSpace(body) || body.Trim().Length < SgInspector.MinNoteChars)
                    problems.Add("Nota \"" + title + "\": el texto debe tener al menos " + SgInspector.MinNoteChars + " caracteres.");
            }
            foreach (var p in Properties)
                if (!p.Inner.outputSlots[0].HasLink(true)) problems.Add("La propiedad \"" + p.Name + "\" no está conectada a nada.");
            return problems;
        }

        // ------------------------------------------------------------------ guardado
        /// <summary>Valida, acomoda, escribe, compila y devuelve el reporte. Lanza si la validación falla (sin escribir).</summary>
        public VfxReport Save()
        {
            if (saved) throw new InvalidOperationException("Save() ya se llamó para " + AssetPath);
            var problems = Validate();
            if (problems.Count > 0)
                throw new InvalidOperationException("VfxGraph.Save(" + AssetPath + ") rechazado:\n- " + string.Join("\n- ", problems));
            saved = true;

            VfxLayout.Apply(this);

            var logErrors = new List<string>();
            var logWarnings = new List<string>();
            void OnLog(string message, string stack, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) logErrors.Add(message);
                else if (type == LogType.Warning && message.IndexOf("vfx", StringComparison.OrdinalIgnoreCase) >= 0) logWarnings.Add(message);
            }

            Application.logMessageReceived += OnLog;
            try
            {
                Inner.SanitizeGraph();
                Inner.UpdateSubAssets();
                Inner.SetExpressionGraphDirty();
                // INT-3: sin cámara que dibuje cada cuadro (batch, estaciones fuera de cuadro en "ver todos", cámaras que
                // se dibujan a mano con Render()) un VFX con el culling por defecto queda "culled" y no simula: los
                // eventos se pierden y la captura sale vacía (visto con PS-04 y con la muestra DSL_Chispas). Las ráfagas
                // del showcase son cortas: se simulan siempre.
                Resource.cullingFlags = VFXCullingFlags.CullNone;
                Resource.WriteAsset();
                VFXGraph.explicitCompile = true;
                try
                {
                    AssetDatabase.ImportAsset(AssetPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                }
                finally
                {
                    VFXGraph.explicitCompile = false;
                }
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
            }

            var report = VfxInspector.Build(AssetPath);
            report.ErrorMessages = report.ErrorMessages.Concat(logErrors).Distinct().ToArray();
            report.WarningMessages = report.WarningMessages.Concat(logWarnings).Distinct().ToArray();
            report.Errors = report.ErrorMessages.Length;
            report.Warnings = report.WarningMessages.Length;
            return report;
        }

        static void EnsureFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder) || AssetDatabase.IsValidFolder(folder)) return;
            var parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }

    /// <summary>Acomodo automático: cada sistema es una columna (Evento, Spawn, Initialize, Update, salidas de arriba a abajo),
    /// los grupos van de izquierda a derecha en el orden declarado, la nota arriba de su grupo y cada propiedad a la izquierda
    /// del primer contexto que la usa.</summary>
    internal static class VfxLayout
    {
        const float Gap = 70f;
        const float StickyHeight = 210f;

        internal static float Height(VFXContext ctx)
        {
            float h = 130f + 28f * ctx.inputSlots.Count;
            foreach (var b in ctx.children)
                h += 46f + 28f * b.inputSlots.Count;
            return h;
        }

        internal static void Apply(VfxGraph g)
        {
            var columnOf = new Dictionary<VfxSystem, float>();
            var groupInfos = new List<VFXUI.GroupInfo>();
            var stickies = new List<VFXUI.StickyNoteInfo>();
            var positioned = new HashSet<VFXContext>();
            float x = 0f;

            foreach (var (title, systems) in g.GroupList)
            {
                float groupX = x;
                float bottom = 0f;
                var contents = new List<VFXNodeID>();
                foreach (var s in systems)
                {
                    columnOf[s] = x;
                    float y = 0f;
                    foreach (var ctx in s.Contexts())
                    {
                        if (positioned.Contains(ctx)) continue; // evento compartido: queda en el primer sistema
                        positioned.Add(ctx);
                        ctx.position = new Vector2(x, y);
                        y += Height(ctx) + Gap;
                        contents.Add(new VFXNodeID(ctx, 0));
                    }
                    bottom = Mathf.Max(bottom, y);
                    x += VfxGraph.ColumnWidth;
                }

                foreach (var note in g.StickyList.Where(n => systems.Contains(n.near)))
                {
                    int index = stickies.Count;
                    stickies.Add(new VFXUI.StickyNoteInfo
                    {
                        title = note.title,
                        contents = note.body,
                        position = new Rect(groupX - ParameterColumn, -StickyHeight - 40f, Mathf.Max(480f, x - groupX - 60f + ParameterColumn), StickyHeight),
                        theme = "Classic",
                        textSize = "Small",
                    });
                    contents.Add(new VFXNodeID(index));
                }
                groupInfos.Add(new VFXUI.GroupInfo { title = title, contents = contents.ToArray(), position = new Rect(groupX - ParameterColumn - 20f, -StickyHeight - 100f, x - groupX + ParameterColumn, bottom + StickyHeight + 100f) });
                x += 140f;
            }

            // propiedades: a la izquierda del primer contexto que las consume, dentro de su grupo
            var stacked = new Dictionary<VFXContext, int>();
            foreach (var p in g.Properties)
            {
                var consumer = Consumers(p.Inner).FirstOrDefault();
                var pos = consumer != null ? consumer.position + new Vector2(-VfxGraph.ParameterOffset, 40f) : new Vector2(-VfxGraph.ParameterOffset, 0f);
                if (consumer != null)
                {
                    stacked.TryGetValue(consumer, out int k);
                    pos.y += 90f * k;
                    stacked[consumer] = k + 1;
                }
                p.Inner.CreateDefaultNode(pos);
                if (consumer != null)
                {
                    var owner = g.Systems.FirstOrDefault(s => s.Contexts().Contains(consumer));
                    int gi = g.GroupList.FindIndex(gr => gr.systems.Contains(owner));
                    if (gi >= 0)
                    {
                        var list = groupInfos[gi].contents.ToList();
                        list.Add(new VFXNodeID(p.Inner, p.Inner.nodes[0].id));
                        groupInfos[gi].contents = list.ToArray();
                    }
                }
            }

            g.Inner.UIInfos.stickyNoteInfos = stickies.ToArray();
            g.Inner.UIInfos.groupInfos = groupInfos.ToArray();
            g.Inner.UIInfos.uiBounds = new Rect(-600f, -400f, x + 600f, 2400f);
        }

        const float ParameterColumn = 320f;

        internal static IEnumerable<VFXContext> Consumers(VFXParameter p)
        {
            foreach (var slot in AllSlots(p.outputSlots[0]))
                foreach (var linked in slot.LinkedSlots)
                {
                    var owner = linked.owner;
                    if (owner is VFXContext c) yield return c;
                    else if (owner is VFXBlock b && b.GetParent() is VFXContext pc) yield return pc;
                }
        }

        static IEnumerable<VFXSlot> AllSlots(VFXSlot s)
        {
            yield return s;
            foreach (var c in s.children)
                foreach (var cc in AllSlots(c)) yield return cc;
        }
    }
}
