using UnityEngine;

namespace LookoutTower
{
    /// <summary>
    /// Whether the player's HUD (prompts, key hints, the insanity bar, the crouch hint) is drawn. Turned off once the
    /// night is over, so nothing sits on top of the ending card.
    /// </summary>
    public static class PlayerHud
    {
        public static bool Hidden { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => Hidden = false;
    }
}
