using System;
using System.Collections.Generic;
using UnityEngine;

namespace VRWeaponSimulator
{
    [Serializable]
    public class WeaponCatalogEntry
    {
        public string id;
        public string displayName;
        public string shortLabel;
        public string categoryLine;
        public GameObject prefab;
        public WeaponAudioProfile audioProfile;
        public bool hasDetachableMagazine = true;
        public Vector3 spawnPosition = new Vector3(0.0f, 1.16f, 0.80f);
        public Vector3 spawnEulerAngles = new Vector3(0f, 90f, 0f);
    }

    /// <summary>
    /// Single source of truth for all weapon platforms available on the workbench.
    /// </summary>
    [CreateAssetMenu(fileName = "WeaponCatalog", menuName = "Weapon Simulator/Weapon Catalog")]
    public class WeaponCatalog : ScriptableObject
    {
        public List<WeaponCatalogEntry> weapons = new();

        public WeaponCatalogEntry FindByPrefabName(string name)
        {
            if (string.IsNullOrEmpty(name) || weapons == null) return null;

            for (int i = 0; i < weapons.Count; i++)
            {
                var entry = weapons[i];
                if (entry == null) continue;
                if (string.Equals(entry.id, name, StringComparison.OrdinalIgnoreCase))
                    return entry;
                if (entry.prefab != null && string.Equals(entry.prefab.name, name, StringComparison.OrdinalIgnoreCase))
                    return entry;
            }
            return null;
        }
    }
}
