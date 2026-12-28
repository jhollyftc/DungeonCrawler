using UnityEngine;

namespace DungeonGen
{
    /// <summary>Cosmetic overrides for the instanced kit only. No gameplay RNG or placement changes.</summary>
    [System.Serializable]
    public sealed class Stonework
    {
        public bool enabled = true;
        public Mesh flags, masonry;
        public Material originalFloor, originalWall;
        public Material sunCourt, astrolabe, splitFlags, lichen;
        public Material countingDays, fault, seep;

        public struct Pick
        {
            internal Stonework palette;
            internal Room room;
            internal bool prison;
            internal Vector3Int cell;
            internal Quaternion rotation;
            internal int salt;
            internal RegionField regions;

            public Material Apply(Mesh mesh, Material original)
            {
                bool floor = mesh == palette.flags && original == palette.originalFloor;
                if (!floor && (mesh != palette.masonry || original != palette.originalWall)) return original;

                // Shared two-cell patches, with an independent roll per wall face.
                int patch = Roll(new Vector3Int(cell.x >> 1, cell.y, cell.z >> 1), salt);
                int roll = Roll(cell * 3 + Vector3Int.RoundToInt(rotation * Vector3.forward), salt);
                Material finish = null;
                if (floor)
                {
                    if (room != null && cell.y == room.Bounds.yMin && !room.Holes.Contains(cell))
                    {
                        bool focal = cell.x == room.Center.x && cell.z == room.Center.z;
                        if (focal)
                        {
                            switch (room.Type)
                            {
                                case RoomType.ThroneRoom: case RoomType.Treasury:
                                case RoomType.Shrine: case RoomType.Reliquary:
                                    finish = palette.sunCourt; break;
                                case RoomType.Library: case RoomType.Study:
                                    finish = palette.astrolabe; break;
                            }
                        }
                    }
                    if (!finish && patch < 23 && roll < 68) finish = palette.lichen;
                    else if (!finish && roll >= 90) finish = palette.splitFlags;
                }
                else if (prison && roll < 7) finish = palette.countingDays;
                else if (patch < 23 && roll < 72) finish = palette.seep;
                else if (roll >= 94) finish = palette.fault;
                // Continue wet/overgrown masonry into the approaches. Keep the
                // room's centrepiece and any prison inscriptions intact.
                if (!prison && regions is { Any:true } && room?.Type is not (RoomType.Start or RoomType.Exit)
                    && (!finish || (finish!=palette.sunCourt && finish!=palette.astrolabe)))
                {
                    int i=regions.Strongest(cell,out float weight);
                    if (i>=0 && patch+roll*.4f<weight*122)
                    {
                        var theme=regions.Sites[i].Definition.habitat;
                        if(theme is RegionDefinition.Habitat.Overgrowth or RegionDefinition.Habitat.Dawn or RegionDefinition.Habitat.Water)
                            finish=floor?palette.lichen:palette.seep;
                        else if(theme is RegionDefinition.Habitat.Embers or RegionDefinition.Habitat.Desecration)
                            finish=floor?palette.splitFlags:palette.fault;
                    }
                }
                return finish ? finish : original;
            }
        }

        internal static int Roll(Vector3Int c, int salt)
        {
            unchecked
            {
                uint h = (uint)(salt ^ c.x * 73856093 ^ c.y * 19349663 ^ c.z * 83492791);
                h = (h ^ (h >> 16)) * 0x7feb352du;
                h = (h ^ (h >> 15)) * 0x846ca68bu;
                return (int)((h ^ (h >> 16)) % 100);
            }
        }

        public Pick At(Room room, bool prison, Vector3Int cell, Quaternion rotation, int seed, int depth, RegionField regions=null)
            => new Pick { palette = this, room = room, prison = prison, cell = cell, rotation = rotation,
                          salt = unchecked(seed + depth * 486187739), regions=regions };
    }
}
