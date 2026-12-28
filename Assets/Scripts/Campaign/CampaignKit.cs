using UnityEngine;

namespace DungeonGen
{
    // Direct references keep the opening independent of randomized room style choices.
    public sealed class CampaignKit : ScriptableObject
    {
        public GameObject[] pieces;
        public GameObject strongbox;
        public WeaponDefinition secondSword;
        public GameObject this[string title] => System.Array.Find(pieces, p => p && p.name == title);
    }
}
