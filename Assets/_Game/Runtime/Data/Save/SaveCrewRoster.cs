using System;
using System.Collections.Generic;
using Game.Core;

namespace Game.Data.Save
{
    [Serializable]
    public sealed class SaveCrewRoster
    {
        public const string Starter = "raccoon";
        public const int MaxBattleSlots = 3;

        public List<string> hired;
        public string[] active;

        public void EnsureDefaults(string previousLeader)
        {
            var known = new HashSet<string>(RoundFighterRig.Playable);
            if (hired == null)
            {
                hired = new List<string> { Starter };
                if (known.Contains(previousLeader) && previousLeader != Starter)
                    hired.Add(previousLeader);
            }

            var seen = new HashSet<string>();
            hired.RemoveAll(id => !known.Contains(id) || !seen.Add(id));
            if (!hired.Contains(Starter))
                hired.Insert(0, Starter);

            if (active == null)
                active = new[] { hired.Contains(previousLeader) ? previousLeader : Starter, "", "" };

            Array.Resize(ref active, MaxBattleSlots);
            if (!hired.Contains(active[0]))
                active[0] = Starter;
            seen.Clear();
            for (var slot = 0; slot < active.Length; slot++)
            {
                if (!hired.Contains(active[slot]) || !seen.Add(active[slot]))
                    active[slot] = string.Empty;
            }
        }

        public bool TryAssign(string id, int slot)
        {
            if (slot < 0 || slot >= active.Length || !hired.Contains(id))
                return false;

            var previous = Array.IndexOf(active, id);
            if (previous == slot)
                return false;
            if (previous >= 0)
            {
                if (previous == 0 && string.IsNullOrEmpty(active[slot]))
                    return false;
                active[previous] = active[slot];
            }
            active[slot] = id;
            return true;
        }
    }
}
