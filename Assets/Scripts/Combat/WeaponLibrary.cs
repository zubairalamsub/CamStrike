using System.Linq;
using UnityEngine;

namespace CamStrike
{
    /// <summary>The weapon list: assets from Resources/Weapons if present, otherwise the built-in defaults.</summary>
    public class WeaponLibrary
    {
        readonly WeaponData[] all;

        public WeaponLibrary()
        {
            all = Resources.LoadAll<WeaponData>("Weapons").OrderBy(w => w.order).ToArray();
            if (all.Length == 0) all = WeaponData.Defaults();
        }

        public int Count => all.Length;
        public WeaponData Get(int index) => all[Mathf.Clamp(index, 0, all.Length - 1)];
    }
}
