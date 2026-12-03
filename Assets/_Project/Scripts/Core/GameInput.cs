using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Beograd42.Core
{
    /// <summary>
    /// Jedno mesto za citanje pritisaka u skill check-ovima: tastatura (Input System) + simulirani pritisci
    /// iz razvojnih alata (auto-igrac u DevFrameCapture), koji rade i kad Editor nije u fokusu.
    /// </summary>
    public static class GameInput
    {
        private static readonly List<(Key key, int frame)> simulated = new();

        /// <summary>Taster je pritisnut u ovom frejmu.</summary>
        public static bool WasPressed(Key key)
        {
            var kb = Keyboard.current;
            if (kb != null && kb[key].wasPressedThisFrame) return true;
            int f = Time.frameCount;
            simulated.RemoveAll(s => s.frame < f);
            return simulated.Exists(s => s.key == key && s.frame == f);
        }

        private static readonly HashSet<Key> held = new();

        /// <summary>Taster se drzi (npr. sprint).</summary>
        public static bool IsHeld(Key key)
        {
            var kb = Keyboard.current;
            return (kb != null && kb[key].isPressed) || held.Contains(key);
        }

        /// <summary>Simulirano drzanje tastera (samo za razvoj/testove).</summary>
        public static void SimulateHold(Key key, bool down)
        {
            if (down) held.Add(key); else held.Remove(key);
        }

        /// <summary>Simuliran pritisak, vazi u sledecem frejmu (samo za razvoj/testove).</summary>
        public static void Simulate(Key key) => simulated.Add((key, Time.frameCount + 1));
    }
}
