using UnityEngine;

namespace DungeonGen
{
    // References keep the original art in one place, including in players.
    public sealed class GrottoCollection : ScriptableObject
    {
        public GameObject caps,azurite,expedition,camp,lantern,hammer;
        public GameObject chest,egg;
    }
}
