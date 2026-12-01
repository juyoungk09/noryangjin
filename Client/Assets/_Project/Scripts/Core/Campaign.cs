using UnityEngine;

namespace Noryangjin.Core
{
    public static class Campaign
    {
        public readonly struct Region
        {
            public readonly string Id;
            public readonly string Name;
            public readonly Vector2 MapPixel;
            public readonly bool IsFinal;

            public Region(string id, string name, Vector2 mapPixel, bool isFinal = false)
            {
                Id = id;
                Name = name;
                MapPixel = mapPixel;
                IsFinal = isFinal;
            }
        }

        public static readonly Region[] Regions =
        {
            new("noryangjin", "노량진", new Vector2(111.5f, 30.5f), true),
            new("suwon", "수원", new Vector2(110f, 40f)),
            new("daejeon", "대전", new Vector2(114f, 60f)),
            new("gwangju", "광주", new Vector2(103f, 95f)),
            new("busan", "부산", new Vector2(147f, 89f)),
        };

        public static readonly string[] TeamNames = { "군인", "시민" };

        private static readonly int[] Winners = { -1, -1, -1, -1, -1 };

        public static int SelectedRegion { get; set; } = -1;
        public static bool IntroShown { get; set; }
        public static bool EndingShown { get; set; }
        public static bool UnlockShown { get; set; }
        public static int PendingRegion { get; private set; } = -1;
        public static int PendingTeam { get; private set; } = -1;

        public static void SetPendingResult(int region, int team)
        {
            PendingRegion = region;
            PendingTeam = team;
        }

        public static void ClearPendingResult()
        {
            PendingRegion = -1;
            PendingTeam = -1;
        }

        public static bool AllNonFinalDone
        {
            get
            {
                for (int i = 0; i < Regions.Length; i++)
                    if (!Regions[i].IsFinal && Winners[i] < 0) return false;
                return true;
            }
        }

        public static readonly string[] TeamIds = { "soldier", "citizen" };

        public static int Winner(int region) => region >= 0 && region < Winners.Length ? Winners[region] : -1;

        public static void SetWinner(int region, int team)
        {
            if (region < 0 || region >= Winners.Length) return;
            Winners[region] = team;
        }

        public static bool IsUnlocked(int region)
        {
            if (!Regions[region].IsFinal) return true;
            for (int i = 0; i < Regions.Length; i++)
                if (!Regions[i].IsFinal && Winners[i] < 0) return false;
            return true;
        }

        public static bool IsPlayable(int region) => Winner(region) < 0 && IsUnlocked(region);

        public static int FinalWinner
        {
            get
            {
                for (int i = 0; i < Regions.Length; i++)
                    if (Regions[i].IsFinal) return Winners[i];
                return -1;
            }
        }

        public static int Wins(int team)
        {
            int n = 0;
            foreach (int w in Winners) if (w == team) n++;
            return n;
        }

        public static string TeamName(int team) => team >= 0 && team < TeamNames.Length ? TeamNames[team] : "?";

        public static int Pack()
        {
            int packed = 0;
            for (int i = 0; i < Winners.Length; i++) packed |= (Winners[i] + 1) << (i * 2);
            return packed;
        }

        public static void Unpack(int packed)
        {
            for (int i = 0; i < Winners.Length; i++) Winners[i] = ((packed >> (i * 2)) & 3) - 1;
        }

        public static void Reset()
        {
            for (int i = 0; i < Winners.Length; i++) Winners[i] = -1;
            SelectedRegion = -1;
            IntroShown = false;
            EndingShown = false;
            UnlockShown = false;
            ClearPendingResult();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Reset();
    }
}
