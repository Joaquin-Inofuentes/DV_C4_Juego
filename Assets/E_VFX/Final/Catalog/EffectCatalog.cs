// VFXFinal · WP-12 · contrato v1
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DaVinci.VFXFinal.Catalog
{
    /// <summary>Los 29 efectos del showcase. Lo genera el editor (<c>Data/Catalog/EffectCatalog.asset</c>).</summary>
    public sealed class EffectCatalog : ScriptableObject
    {
        public int ContractVersion;

        [SerializeField] private List<EffectDefinition> effects = new List<EffectDefinition>();

        /// <summary>Los efectos en el orden en que se cargaron (el generador los ordena por número).</summary>
        public IReadOnlyList<EffectDefinition> Effects => effects;

        /// <summary>Busca por código ("SH-OP-01"). Devuelve null si no existe o si el código es nulo o vacío.</summary>
        public EffectDefinition Find(string code)
        {
            if (string.IsNullOrEmpty(code))
            {
                return null;
            }

            for (int i = 0; i < effects.Count; i++)
            {
                EffectDefinition effect = effects[i];
                if (effect != null && string.Equals(effect.Code, code, StringComparison.Ordinal))
                {
                    return effect;
                }
            }

            return null;
        }

        /// <summary>Reemplaza la lista de efectos (lo usa el generador del catálogo). Ignora los nulos.</summary>
        public void SetEffects(IReadOnlyList<EffectDefinition> definitions)
        {
            effects.Clear();
            if (definitions == null)
            {
                return;
            }

            for (int i = 0; i < definitions.Count; i++)
            {
                if (definitions[i] != null)
                {
                    effects.Add(definitions[i]);
                }
            }
        }
    }
}
