using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class FighterPalette : MonoBehaviour
{
    [Serializable]
    private struct PaletteColor
    {
        public Material originalMaterial;
        public Color altColor;

        public string colorProperty;
    }

    [SerializeField] private Transform modelRoot;
    [SerializeField] private PaletteColor[] altPalette = Array.Empty<PaletteColor>();

    private readonly Dictionary<Material, Material> altMaterials = new();

    public void ApplyAltPalette()
    {
        if (altMaterials.Count == 0)
        {
            foreach (PaletteColor entry in altPalette)
            {
                Material original = entry.originalMaterial;
                if (original == null || altMaterials.ContainsKey(original))
                    continue;

                bool useMainColor = string.IsNullOrWhiteSpace(entry.colorProperty);
                if (!useMainColor && !original.HasProperty(entry.colorProperty))
                {
                    Debug.LogWarning($"Material {original.name} has no property named {entry.colorProperty}.", this);
                    continue;
                }

                // copy the material so only this fighter gets the alt color
                Material replacement = new Material(original);
                if (useMainColor)
                    replacement.color = entry.altColor;
                else
                    replacement.SetColor(entry.colorProperty, entry.altColor);

                altMaterials.Add(original, replacement);
            }
        }

        Transform root = modelRoot != null ? modelRoot : transform;
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = renderer.sharedMaterials;
            bool changed = false;

            for (int slot = 0; slot < materials.Length; slot++)
            {
                Material original = materials[slot];
                if (original != null && altMaterials.TryGetValue(original, out Material replacement))
                {
                    materials[slot] = replacement;
                    changed = true;
                }
            }

            if (changed)
                renderer.sharedMaterials = materials;
        }
    }

    private void OnDestroy()
    {
        foreach (Material material in altMaterials.Values)
            Destroy(material);
    }
}
