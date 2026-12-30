using UnityEngine;

namespace CamStrike
{
    /// <summary>One built weapon: the body plus the parts that move when it fires and reloads.</summary>
    public class GunRig
    {
        public enum Action { Slide, Pump, Bolt }

        public Transform Root;
        public Transform Slide;     // pistol slide, rifle bolt, shotgun pump, sniper bolt
        public Transform Magazine;  // null for the shotgun, which loads shell by shell
        public Transform Trigger;
        public Action Cycle;
        public float SlideTravel;
        public Vector3 Muzzle;
        public Vector3 Eject;
        public Color ShellColor = new Color(0.86f, 0.62f, 0.25f);
        public float FlashSize = 1f;

        /// <summary>Where the gun sits in the player's hand view.</summary>
        public Vector3 HandPosition;
        /// <summary>Middle of the gun, so it turns around its centre on the menu.</summary>
        public Vector3 Centre;
        public float Length;
    }
}
