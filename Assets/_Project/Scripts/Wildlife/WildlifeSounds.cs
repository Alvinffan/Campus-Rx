using System;
using UnityEngine;

namespace CampusRx.Wildlife
{
    public enum AnimalCall { SwanHonks, CatMeow }

    /// <summary>Animals ask for a call to be played at their position; CampusAudio listens and plays it in 3D.</summary>
    public static class WildlifeSounds
    {
        public static event Action<AnimalCall, Vector3> Called;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Called = null;

        public static void Raise(AnimalCall call, Vector3 at) => Called?.Invoke(call, at);
    }
}
