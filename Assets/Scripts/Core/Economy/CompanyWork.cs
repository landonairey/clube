using UnityEngine;

namespace Clube.Core
{
    /// <summary>
    /// The rules and the map of the opening tutorial's job at the Mining Corp (GL479, GL514): what the company pays for the
    /// stone handed in, and where its warehouse, work fields and stone mountain are on the tutorial map. Heights are world
    /// metres; x runs east and z north. The fields are open to the south, where the warehouse stands across them, and the
    /// mountain rises steeply on the other three sides. Kept apart from the scene so they can be tested.
    /// </summary>
    public static class CompanyWork
    {
        /// <summary>The worker's share of the stone's price: 10c for every 100c.</summary>
        public const float WageShare = 0.1f;

        /// <summary>Height of the work fields and the warehouse floor.</summary>
        public const float Ground = 20f;

        /// <summary>Stone the company wants handed in by <see cref="QuotaHour"/> on day 1; each day doubles it (GL534, GL555).</summary>
        public const int QuotaStep = 1024;

        /// <summary>The hour work starts; nobody digs before it (GL555).</summary>
        public const float WorkStartHour = 9f;

        /// <summary>The hour work ends, and the quota is checked; nobody digs after it.</summary>
        public const float QuotaHour = 17f;

        /// <summary>True during work hours, 09:00 to 17:00, the only time digging is allowed (GL555).</summary>
        public static bool IsWorkHour(float hour)
        {
            float h = Mathf.Repeat(hour, 24f);
            return h >= WorkStartHour && h < QuotaHour;
        }

        /// <summary>The stone that must be mined and handed in on a day (1-based): 1024, 2048, 4096, 8192, ... (GL555).</summary>
        public static int Quota(int day)
        {
            return QuotaStep << Mathf.Clamp(day - 1, 0, 20);
        }

        /// <summary>
        /// The work fields (and the warehouse south of them): x from <see cref="Fields"/>.xMin to xMax, z up to yMax. GL989:
        /// deep enough north for the open pit (<see cref="PitCentre"/>) to sit wholly inside them, past the warehouse's back.
        /// </summary>
        public static readonly Rect Fields = new Rect(30f, 18f, 40f, 37f);

        /// <summary>
        /// The warehouse's footprint, across the fields' open south end: the crew's barracks. GL989: half the floor it had
        /// (26 x 15 m against 36 x 22 m), the stores behind the dorm hall the part cut down. GL998: halved again, to 13 x 15 m
        /// round the same middle (x 50), the bunks in two rows along the dorm hall's side walls.
        /// </summary>
        public static readonly Rect Warehouse = new Rect(43.5f, 1f, 13f, 15f);

        /// <summary>
        /// GL734: the ground the tutorial takes, the fields and the warehouse across their south end; on the bounded map it
        /// is the quarry's place beside its settlement (<see cref="QuarryYard"/>). GL989: only <see cref="Grounds"/> is
        /// levelled there; the rest is the land as it lies, with the pit cut into it.
        /// </summary>
        public static readonly Rect Yard = Rect.MinMaxRect(30f, 0f, 70f, 55f);

        /// <summary>
        /// GL989: the company's level ground on the bounded map: the warehouse and the strip behind its back wall where the
        /// player wakes, the crew lead waits and the tool shed and ore cart stand. Levelled like a building's plot. GL998:
        /// narrowed with the warehouse to 23 x 21 m (was 38 x 21), room for the tool shed west of the back door and the cart east.
        /// </summary>
        public static readonly Rect Grounds = Rect.MinMaxRect(38.5f, 0f, 61.5f, 21f);

        /// <summary>GL989: the middle of the crew's open pit, north of the warehouse's back.</summary>
        public static readonly Vector2 PitCentre = new Vector2(50f, 38f);

        /// <summary>GL989: the open pit's floor radius (a working floor, not a hole) and the furthest its rim reaches.</summary>
        public const float PitFloor = 4f, PitRim = 16f;

        /// <summary>The pit's levels already dug when the tutorial starts on level ground: five, so its floor is under the dirt.</summary>
        public const int PitStartLevel = 5;

        /// <summary>
        /// GL989: metres of grass and dirt the pit's floor is cut under: the generated top layers (0.25 m of grass, dirt down to
        /// 4 m) and half a metre more, so the workers' floor is stone.
        /// </summary>
        public const float PitSoil = 4.5f;

        /// <summary>Metres the mountain climbs for each metre out from the fields: steeper than the player can walk.</summary>
        public const float MountainSlope = 1.6f;

        /// <summary>The mountain's height over the fields at its highest.</summary>
        public const float MountainRise = 66f;

        /// <summary>What the company pays for stone of this price.</summary>
        public static float Wage(float price)
        {
            return Mathf.Max(0f, price) * WageShare;
        }

        /// <summary>Metres from a point (x, z) out of the open ground: the fields, and the strip south of them.</summary>
        public static float OutOfFields(float x, float z)
        {
            float dx = Mathf.Max(Mathf.Max(Fields.xMin - x, x - Fields.xMax), 0f);
            float dz = Mathf.Max(z - Fields.yMax, 0f);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>The ground's height at a point (x, z): the level fields, and the mountain round them, a little uneven.</summary>
        public static float Height(float x, float z)
        {
            float away = OutOfFields(x, z);
            if (away <= 0f)
            {
                return Ground;
            }
            // A rounded foot, then the steep face up to the flat top.
            float rise = Mathf.Min(MountainRise, away * MountainSlope);
            float foot = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(away / 2f));
            float rough = 2.5f * Mathf.Sin(x * 0.21f + z * 0.07f) * Mathf.Sin(z * 0.17f - x * 0.05f);
            return Ground + foot * rise + Mathf.Clamp01(away / 4f) * rough;
        }
    }
}
