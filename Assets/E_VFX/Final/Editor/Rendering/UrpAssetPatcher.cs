// VFXFinal · WP-17 · contrato v1
using System;
using DaVinci.VFXFinal.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DaVinci.VFXFinal.Editor.Rendering
{
    /// <summary>
    /// Única edición a un asset existente en la Fase 1 (plan, 10.1): agrega <c>VFXFinal_Renderer</c> como índice 2 de
    /// <c>m_RendererDataList</c> en <c>Assets/Settings/URP-HighFidelity.asset</c>, por SerializedObject. Idempotente;
    /// verifica que los índices 0 y 1 no cambiaron y no toca ningún otro campo. Reversión: quitar la entrada 2.
    /// </summary>
    public static class UrpAssetPatcher
    {
        public const string UrpAssetPath = "Assets/Settings/URP-HighFidelity.asset";
        public const string RendererListProperty = "m_RendererDataList";

        /// <summary>Índice del renderer del examen en la lista del asset de URP.</summary>
        public static int RendererIndex => 2;

        public static void Apply(ILog log)
        {
            Apply(log, UrpAssetPath, RendererDataBuilder.AssetPath);
        }

        /// <summary>Variante con rutas explícitas (los tests trabajan sobre una copia del asset de URP).</summary>
        public static void Apply(ILog log, string urpAssetPath, string rendererPath)
        {
            if (log == null)
            {
                throw new ArgumentNullException(nameof(log));
            }

            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(urpAssetPath);
            if (urp == null)
            {
                Fail(log, "no se encontró el asset de URP en " + urpAssetPath + ".");
            }

            var renderer = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(rendererPath);
            if (renderer == null)
            {
                Fail(log, "no se encontró el renderer en " + rendererPath + " (correr antes RendererDataBuilder.Build).");
            }

            var so = new SerializedObject(urp);
            SerializedProperty list = so.FindProperty(RendererListProperty);
            if (list == null || !list.isArray)
            {
                Fail(log, "el asset " + urpAssetPath + " no tiene " + RendererListProperty + ".");
            }

            int index = RendererIndex;
            if (list.arraySize < index)
            {
                Fail(log, urpAssetPath + " tiene " + list.arraySize + " renderers; se esperaban al menos " + index + " (índices 0 y 1 intactos).");
            }

            UnityEngine.Object before0 = list.GetArrayElementAtIndex(0).objectReferenceValue;
            UnityEngine.Object before1 = list.GetArrayElementAtIndex(1).objectReferenceValue;
            for (int i = 0; i < list.arraySize; i++)
            {
                if (i != index && list.GetArrayElementAtIndex(i).objectReferenceValue == renderer)
                {
                    Fail(log, "el renderer ya está en el índice " + i + " de " + urpAssetPath + "; no se mueve (revisar a mano).");
                }
            }

            if (list.arraySize > index)
            {
                UnityEngine.Object current = list.GetArrayElementAtIndex(index).objectReferenceValue;
                if (current == renderer)
                {
                    log.Info("UrpAssetPatcher: el renderer ya está en el índice " + index + "; sin cambios.");
                    return;
                }

                if (current != null)
                {
                    Fail(log, "el índice " + index + " de " + urpAssetPath + " ya lo ocupa '" + current.name + "'; no se pisa.");
                }
            }
            else
            {
                list.arraySize = index + 1;
            }

            list.GetArrayElementAtIndex(index).objectReferenceValue = renderer;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);
            AssetDatabase.SaveAssetIfDirty(urp);

            var check = new SerializedObject(urp);
            SerializedProperty after = check.FindProperty(RendererListProperty);
            if (after.GetArrayElementAtIndex(0).objectReferenceValue != before0
                || after.GetArrayElementAtIndex(1).objectReferenceValue != before1
                || after.GetArrayElementAtIndex(index).objectReferenceValue != renderer)
            {
                Fail(log, "verificación fallida: los índices 0 y 1 cambiaron o el 2 no quedó asignado en " + urpAssetPath + ".");
            }

            log.Info("UrpAssetPatcher: renderer agregado como índice " + index + " de " + urpAssetPath + ".");
        }

        /// <summary>Renderer de la lista del asset de URP en <paramref name="index"/>; null si no existe. Para tests.</summary>
        public static ScriptableRendererData RendererAt(string urpAssetPath, int index)
        {
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(urpAssetPath);
            if (urp == null)
            {
                return null;
            }

            SerializedProperty list = new SerializedObject(urp).FindProperty(RendererListProperty);
            if (list == null || index < 0 || index >= list.arraySize)
            {
                return null;
            }

            return list.GetArrayElementAtIndex(index).objectReferenceValue as ScriptableRendererData;
        }

        /// <summary>Cantidad de renderers del asset de URP; -1 si no se encuentra. Para tests.</summary>
        public static int RendererCount(string urpAssetPath)
        {
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(urpAssetPath);
            SerializedProperty list = urp != null ? new SerializedObject(urp).FindProperty(RendererListProperty) : null;
            return list != null ? list.arraySize : -1;
        }

        private static void Fail(ILog log, string message)
        {
            string full = "UrpAssetPatcher: " + message;
            log.Error(full);
            throw new InvalidOperationException(full);
        }
    }
}
