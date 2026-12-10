using UnityEngine;

namespace UrbanJump
{
    /// <summary>
    /// Physics layer names used by the movement modules. The setup menu
    /// (Urban Jump > 1. Setup Project) creates them in the Tag Manager.
    /// - Wallrunnable: surfaces you can wall-run / wall-kick on.
    /// - Mantleable: surfaces whose top edges you can mantle / vault onto.
    /// - Player: the player capsule (excluded from all movement probes).
    /// Anything on Default is solid and walkable but triggers no parkour move.
    /// </summary>
    public static class GameLayers
    {
        public const string PlayerName = "Player";
        public const string WallrunnableName = "Wallrunnable";
        public const string MantleableName = "Mantleable";

        public static int Player => Resolve(PlayerName);
        public static int Wallrunnable => Resolve(WallrunnableName);
        public static int Mantleable => Resolve(MantleableName);

        /// <summary>Everything the player collides with (all layers except Player and Ignore Raycast).</summary>
        public static int SolidMask
        {
            get
            {
                int mask = ~0;
                int p = Player;
                if (p >= 0) mask &= ~(1 << p);
                mask &= ~(1 << 2); // Ignore Raycast
                return mask;
            }
        }

        public static int WallrunMask => MaskOf(Wallrunnable);
        public static int MantleMask => MaskOf(Mantleable);

        static int MaskOf(int layer) => layer >= 0 ? (1 << layer) : 0;

        static int Resolve(string name)
        {
            int l = LayerMask.NameToLayer(name);
            if (l < 0 && !s_warned)
            {
                s_warned = true;
                Debug.LogWarning($"[UrbanJump] Layer '{name}' is missing. Run 'Urban Jump > 1. Setup Project' to create the physics layers.");
            }
            return l;
        }

        static bool s_warned;
    }
}
