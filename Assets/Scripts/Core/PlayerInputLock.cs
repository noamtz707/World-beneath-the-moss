using System.Collections.Generic;

namespace WorldBeneathTheMoss
{
    /// <summary>
    /// Blocks player and camera input while something needs it (pause menu, reading a scroll...).
    /// Each system locks with itself as the owner, so two locks never release each other.
    /// </summary>
    public static class PlayerInputLock
    {
        static readonly HashSet<object> Owners = new HashSet<object>();

        public static bool IsLocked => Owners.Count > 0;

        public static void Lock(object owner) => Owners.Add(owner);
        public static void Unlock(object owner) => Owners.Remove(owner);

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => Owners.Clear(); // safe with "Enter Play Mode" options that skip domain reload
    }
}
