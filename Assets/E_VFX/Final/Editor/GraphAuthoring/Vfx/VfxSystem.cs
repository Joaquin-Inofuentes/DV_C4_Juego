// VFXFinal · WP-16 · contrato v1
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.VFX;
using UnityEngine;

namespace DaVinci.VFXFinal.GraphAuthoring
{
    /// <summary>
    /// Un sistema de partículas: Spawn (opcional, se crea con SpawnBurst/SpawnRate) -> Initialize -> Update -> salidas.
    /// Bloques por nombre de clase del paquete ("SetAttribute", "PositionSphere", "Gravity"...). En la lista de slots,
    /// un nombre que empieza con "@" es un setting del bloque (ej. ("@attribute", "lifetime"), ("@Random", "Uniform")):
    /// los settings se aplican antes que los slots. Los slots admiten rutas con punto ("arcSphere.sphere.radius").
    /// </summary>
    public sealed class VfxSystem
    {
        internal readonly VfxGraph Graph;
        internal readonly string Name;
        internal VFXBasicSpawner Spawner;
        internal readonly VFXBasicInitialize Initialize;
        internal readonly VFXBasicUpdate UpdateContext;
        internal readonly List<VFXContext> Outputs = new List<VFXContext>();
        internal readonly List<VfxEvent> Events = new List<VfxEvent>();
        internal readonly List<string> Notes = new List<string>();

        internal VfxSystem(VfxGraph graph, string name, int capacity, VfxSpace space)
        {
            Graph = graph;
            Name = name;
            Initialize = ScriptableObject.CreateInstance<VFXBasicInitialize>();
            UpdateContext = ScriptableObject.CreateInstance<VFXBasicUpdate>();
            graph.Inner.AddChild(Initialize);
            graph.Inner.AddChild(UpdateContext);
            Initialize.LinkTo(UpdateContext);
            var data = Initialize.GetData();
            if (data == null) throw new InvalidOperationException("Initialize sin datos de partículas.");
            data.SetSettingValue("capacity", (uint)Mathf.Max(1, capacity));
            if (data is VFXDataParticle particles)
            {
                particles.space = space == VfxSpace.World ? VFXCoordinateSpace.World : VFXCoordinateSpace.Local;
                VfxInternals.ApplySetting(particles, "boundsMode", "Automatic");
            }
            data.title = name;
        }

        /// <summary>Sistema con bounds manuales (por defecto son automáticos: simula siempre).</summary>
        public VfxSystem Bounds(Vector3 center, Vector3 size)
        {
            var data = Initialize.GetData();
            VfxInternals.ApplySetting(data, "boundsMode", "Manual");
            var slot = VfxInternals.FindSlot(Initialize, "bounds");
            if (slot != null)
            {
                VfxInternals.SetSlot(VfxInternals.FindSlot(Initialize, "bounds.center"), center, Name + ".Bounds.center");
                VfxInternals.SetSlot(VfxInternals.FindSlot(Initialize, "bounds.size"), size, Name + ".Bounds.size");
            }
            return this;
        }

        VFXBasicSpawner EnsureSpawner()
        {
            if (Spawner != null) return Spawner;
            Spawner = ScriptableObject.CreateInstance<VFXBasicSpawner>();
            Graph.Inner.AddChild(Spawner);
            Spawner.LinkTo(Initialize);
            return Spawner;
        }

        /// <summary>Ráfaga única de <paramref name="count"/> partículas cada vez que llega <paramref name="onEvent"/>
        /// (null = al iniciar, evento OnPlay).</summary>
        public VfxSystem SpawnBurst(VfxValue count, VfxEvent onEvent)
        {
            var sp = EnsureSpawner();
            AddBlock(sp, "VFXSpawnerBurst", new (string, VfxValue)[] { ("Count", count) });
            if (onEvent != null)
            {
                onEvent.Inner.LinkTo(sp, 0, 0);
                if (!Events.Contains(onEvent)) Events.Add(onEvent);
            }
            return this;
        }

        /// <summary>Emisión continua de <paramref name="rate"/> partículas por segundo.</summary>
        public VfxSystem SpawnRate(VfxValue rate)
        {
            var sp = EnsureSpawner();
            AddBlock(sp, "VFXSpawnerConstantRate", new (string, VfxValue)[] { ("Rate", rate) });
            return this;
        }

        /// <summary>Conecta un evento al Start (índice 0) o Stop (índice 1) del spawn.</summary>
        public VfxSystem StartOn(VfxEvent onEvent) { EnsureSpawner(); onEvent.Inner.LinkTo(Spawner, 0, 0); if (!Events.Contains(onEvent)) Events.Add(onEvent); return this; }

        public VfxSystem StopOn(VfxEvent onEvent) { EnsureSpawner(); onEvent.Inner.LinkTo(Spawner, 0, 1); if (!Events.Contains(onEvent)) Events.Add(onEvent); return this; }

        /// <summary>Agrega un bloque al Initialize.</summary>
        public VfxSystem Init(string blockType, params (string slot, VfxValue value)[] slots)
        {
            AddBlock(Initialize, blockType, slots);
            return this;
        }

        /// <summary>Agrega un bloque al Update.</summary>
        public VfxSystem Update(string blockType, params (string slot, VfxValue value)[] slots)
        {
            AddBlock(UpdateContext, blockType, slots);
            return this;
        }

        /// <summary>Atajo: Set Attribute (Initialize) con valor fijo. Ej. InitSet("lifetime", 1.5f).</summary>
        public VfxSystem InitSet(string attribute, VfxValue value)
        {
            return Init("SetAttribute", ("@attribute", attribute), (Capital(attribute), value));
        }

        /// <summary>Atajo: Set Attribute (Initialize) aleatorio entre A y B. Con vectores el azar es por componente
        /// (PerComponent); con "Uniform" un único número mezcla A y B y las partículas quedan sobre la recta A-B.
        /// Ej. InitRandom("velocity", v1, v2).</summary>
        public VfxSystem InitRandom(string attribute, VfxValue a, VfxValue b)
        {
            bool vector = a?.Literal is Vector2 || a?.Literal is Vector3 || a?.Literal is Vector4 || a?.Literal is Color
                       || (a?.Property != null && a.Property.Type != VfxType.Float && a.Property.Type != VfxType.Int);
            return Init("SetAttribute", ("@attribute", attribute), ("@Random", vector ? "PerComponent" : "Uniform"), ("A", a), ("B", b));
        }

        /// <summary>Atajo: Set Attribute en Update.</summary>
        public VfxSystem UpdateSet(string attribute, VfxValue value)
        {
            return Update("SetAttribute", ("@attribute", attribute), (Capital(attribute), value));
        }

        static string Capital(string s) { return string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1); }

        /// <summary>Bloque subgraph de VFX (.vfxblock) en el contexto indicado.</summary>
        public VfxSystem SubgraphBlock(string assetPath, VfxStage stage)
        {
            var sub = AssetDatabase.LoadAssetAtPath<VisualEffectSubgraphBlock>(assetPath);
            if (sub == null) throw new InvalidOperationException("No existe el subgraph de bloque " + assetPath);
            var block = ScriptableObject.CreateInstance<VFXSubgraphBlock>();
            VfxInternals.ApplySetting(block, "m_Subgraph", sub);
            ContextFor(stage).AddChild(block);
            return this;
        }

        VFXContext ContextFor(VfxStage stage)
        {
            switch (stage)
            {
                case VfxStage.Initialize: return Initialize;
                case VfxStage.Update: return UpdateContext;
                default:
                    if (Outputs.Count == 0) throw new InvalidOperationException("El sistema " + Name + " no tiene salida todavía.");
                    return Outputs[Outputs.Count - 1];
            }
        }

        /// <summary>Salida de quads que miran a la cámara. Con <paramref name="shaderGraphPath"/> usa ese Shader Graph
        /// (debe tener Support VFX Graph); la mezcla la decide el grafo. Sin grafo, usa <paramref name="blend"/>.</summary>
        public VfxSystem OutputQuad(string shaderGraphPath, VfxBlend blend, Action<VfxOutput> setup)
        {
            var ctx = ScriptableObject.CreateInstance<VFXPlanarPrimitiveOutput>();
            ConfigureOutput(ctx, shaderGraphPath, blend);
            var output = new VfxOutput(this, ctx);
            output.Block("Orient", ("@mode", "FaceCameraPlane"));
            setup?.Invoke(output);
            return this;
        }

        /// <summary>Salida de mallas (una malla por partícula) con un Shader Graph con Support VFX Graph.</summary>
        public VfxSystem OutputMesh(Mesh mesh, string shaderGraphPath, Action<VfxOutput> setup)
        {
            var ctx = ScriptableObject.CreateInstance<VFXMeshOutput>();
            ConfigureOutput(ctx, shaderGraphPath, VfxBlend.Opaque);
            var meshSlot = ctx.inputSlots.FirstOrDefault(s => s.property.type == typeof(Mesh));
            if (meshSlot != null && mesh != null) meshSlot.value = mesh;
            setup?.Invoke(new VfxOutput(this, ctx));
            return this;
        }

        void ConfigureOutput(VFXAbstractRenderedOutput ctx, string shaderGraphPath, VfxBlend blend)
        {
            Graph.Inner.AddChild(ctx);
            ctx.SetSettingValue("blendMode", ToBlend(blend));
            if (!string.IsNullOrEmpty(shaderGraphPath))
            {
                var sg = VfxInternals.LoadVfxShaderGraph(shaderGraphPath);
                if (sg == null) throw new InvalidOperationException("El Shader Graph " + shaderGraphPath + " no existe o no tiene Support VFX Graph activado.");
                ctx.SetSettingValue("shaderGraph", sg);
                Graph.ShaderGraphPaths.Add(shaderGraphPath);
            }
            UpdateContext.LinkTo(ctx);
            Outputs.Add(ctx);
        }

        static VFXAbstractRenderedOutput.BlendMode ToBlend(VfxBlend b)
        {
            switch (b)
            {
                case VfxBlend.Additive: return VFXAbstractRenderedOutput.BlendMode.Additive;
                case VfxBlend.Premultiply: return VFXAbstractRenderedOutput.BlendMode.AlphaPremultiplied;
                case VfxBlend.Opaque: return VFXAbstractRenderedOutput.BlendMode.Opaque;
                default: return VFXAbstractRenderedOutput.BlendMode.Alpha;
            }
        }

        internal VFXBlock AddBlock(VFXContext ctx, string blockType, (string slot, VfxValue value)[] slots)
        {
            var t = VfxInternals.BlockType(blockType);
            if (t == null) throw new InvalidOperationException("No existe el bloque \"" + blockType + "\" (nombre de clase del paquete, ej. SetAttribute, PositionSphere, Gravity).");
            var block = (VFXBlock)ScriptableObject.CreateInstance(t);
            var where = Name + "." + ctx.GetType().Name.Replace("VFXBasic", "") + "." + blockType;
            if (slots != null)
                foreach (var (name, value) in slots)
                    if (name != null && name.StartsWith("@"))
                        VfxInternals.ApplySetting(block, name.Substring(1), value?.Literal);
            if (!ctx.AcceptChild(block))
                throw new InvalidOperationException(where + ": el bloque no es compatible con " + ctx.GetType().Name + ".");
            ctx.AddChild(block);
            if (slots != null)
                foreach (var (name, value) in slots)
                {
                    if (name == null || name.StartsWith("@")) continue;
                    var slot = VfxInternals.FindSlot(block, name);
                    if (slot == null) throw new InvalidOperationException(where + " no tiene el slot \"" + name + "\". Slots: " + VfxInternals.SlotList(block));
                    VfxInternals.SetSlot(slot, value, where + "." + name);
                }
            return block;
        }

        internal IEnumerable<VFXContext> Contexts()
        {
            foreach (var e in Events) yield return e.Inner;
            if (Spawner != null) yield return Spawner;
            yield return Initialize;
            yield return UpdateContext;
            foreach (var o in Outputs) yield return o;
        }

        public override string ToString() { return Name; }
    }
}
