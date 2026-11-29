using System.Collections.Generic;
using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// The player's quest checklist (GL216): a <see cref="QuestLog"/> of the beginning path ("Main Objectives") and
    /// goals beside it ("Side Quests"), ticked off by watching the game: what the player carries, makes, places,
    /// sells, buys, carves and finds. The field log's quest page lists them (<see cref="FieldLogScreen"/>) and the
    /// HUD shows the active one under the lab HUD box (<see cref="QuestHud"/>). Saved with the player (save version 3).
    /// </summary>
    /// <remarks>
    /// Most quests are checked against the inventory a few times a second, so one counts however the item came
    /// (picked up, made, bought or loaded from a save); the rest listen for the moment they happen.
    /// </remarks>
    public class PlayerQuests : MonoBehaviour, IGuiDrawer
    {
        public const string MainSection = "Main Objectives";
        public const string SideSection = "Side Quests";

        /// <summary>GL744: the first quest: walk onto the family's parcel (<see cref="ParcelEntryQuest"/>).</summary>
        public const string EnterParcel = "enter-parcel";

        // Seconds between looks at the inventory.
        private const float CheckInterval = 0.25f;
        private const float CoinGoal = 10000f;
        private const float FirstCoinGoal = 1000f;
        private const int LandlordParcels = 10;
        private const float FurnaceQualityGoal = 0.9f;
        private const float NoticeSeconds = 4f;

        private static readonly string[] Ingots = { "tin-ingot", "copper-ingot", "bronze-ingot", "silver-ingot", "gold-ingot" };

        // What to do next, for the early quests (GL447), shown under the quest box.
        private static readonly System.Collections.Generic.Dictionary<string, string> Tips = new System.Collections.Generic.Dictionary<string, string>
        {
            [EnterParcel] = "Follow the yellow arrow. The land under it is your family's: it is the only ground you may dig.",
            ["pick-up-stone"] = "Loose stones on the surface can be collected by hand; hard rock stone needs a tool to gather.",
            ["hand-axe"] = "Right click a boulder to claim it. Press E to open Inventory, put a Stone in your Right Hand, then use 1-5 or mouse wheel to cycle equipped items. Right click the boulder with the Stone in hand (or press E on the boulder and select the Hand Axe recipe to craft).",
            ["gather-wood"] = "Use the hand axe to cut down a birch tree. Maple trees need a better tool. Climb trees by holding SPACE to cut off smaller sections of limbs. As your Woodcutting level increases so does your tree cutting yield.",
            ["campfire"] = "Raise your Crafting skill toward the campfire: make sticks at a Stump, or hand axes on a boulder. Then CRAFT a Campfire at the Stump, and press B to BUILD the Campfire on the ground",
            ["first-ore"] = "Raise your Crafting skill to unlock making tools. Tin ore shows at the surface; gather it with a tool. Shovels clear soft dirt and grass best, the stone pick works hard ore.",
            ["smelt-bun"] = "Use the campfire, with fuel, to smelt the tin ore.",
            ["bronze"] = "Copper ore is buried below the surface; dig for it with tools. If you get stuck, you can climb out of a hole by holding SPACE.",
            ["flat-rock"] = "Use the chisel to carve a level 3 x 3 working area on solid stone.",
        };

        /// <summary>The tip for a quest (GL447), or null when it has none.</summary>
        public static string TipFor(string questId)
        {
            return questId != null && Tips.TryGetValue(questId, out string tip) ? tip : null;
        }

        private PlayerInventory inventory;
        private PlayerWallet wallet;
        private PlayerJournal journal;
        private PlayerSkills skills;
        private PlayerBuilder builder;
        private MerchantPanel merchant;
        private PlayerParcels parcels;
        private FlatRockCarver carver;
        private RestScreen rest;
        private float nextCheck;
        private string notice;
        private float noticeUntil;
        private readonly HashSet<string> carried = new HashSet<string>();

        /// <summary>The checklist.</summary>
        public QuestLog Log { get; } = CreateLog();

        /// <summary>The checklist every game starts with.</summary>
        public static QuestLog CreateLog()
        {
            var log = new QuestLog();
            log.Add(EnterParcel, "Enter your family's parcel", MainSection);
            log.Add("pick-up-stone", "Pick up a stone", MainSection);
            log.Add("hand-axe", "Craft a stone into a hand axe on a boulder", MainSection);
            log.Add("gather-wood", "Gather wood", MainSection);
            log.Add("campfire", "Build a campfire", MainSection);
            log.Add("first-ore", "Gather your first ore", MainSection);
            log.Add("smelt-bun", "Smelt ore into a bun", MainSection);
            log.Add("bronze", "Smelt copper and tin into bronze", MainSection);
            log.Add("flat-rock", "Chisel a stone boulder into a flat rock", MainSection);
            log.Add("flat-rock-ingot", "Craft Bronze Ingot on Flat Rock", MainSection);
            log.Add("flat-rock-pick", "Craft Bronze Pick on Flat Rock", MainSection);
            log.Add("sell", "Sell an item to the merchant", SideSection);
            log.Add("coins-1k", "Have 1k coins", SideSection);
            log.Add("parcel", "Buy another parcel of land", SideSection);
            log.Add("coins", "Have 10k coins", SideSection);
            log.Add("landlord", "Landlord: own 10 parcels of land", SideSection);
            log.Add("clay-furnace", "Build a clay furnace of over 90% quality", SideSection);
            log.Add("smelt-crushed", "Smelt crushed ore into a bun", SideSection);
            log.Add("find-gold", "Find gold!", SideSection);
            log.Add("collect-all", "Collect them all! Have an ingot of tin, copper, bronze, silver and gold at once", SideSection);
            log.Add("sleep", "Sleep through the night", SideSection);
            return log;
        }

        private void Awake()
        {
            inventory = GetComponent<PlayerInventory>();
            wallet = GetComponent<PlayerWallet>();
            journal = GetComponent<PlayerJournal>();
            skills = GetComponent<PlayerSkills>();
            builder = GetComponent<PlayerBuilder>();
            merchant = GetComponent<MerchantPanel>();
            parcels = GetComponent<PlayerParcels>();
            carver = GetComponent<FlatRockCarver>();
            rest = GetComponent<RestScreen>();
            gameObject.AddComponent<ParcelEntryQuest>();
        }

        private void OnEnable()
        {
            GuiHost.Add(this);
            Log.Completed += OnCompleted;
            if (skills != null)
            {
                skills.RecipeFinished += OnRecipeFinished;
            }
            if (builder != null)
            {
                builder.Placed += OnPlaced;
            }
            if (merchant != null)
            {
                merchant.Sold += OnSold;
            }
            if (parcels != null)
            {
                parcels.Bought += OnBought;
            }
            if (carver != null)
            {
                carver.Made += OnFlatRock;
            }
            if (rest != null)
            {
                rest.Rested += OnRested;
            }
        }

        private void OnDisable()
        {
            GuiHost.Remove(this);
            Log.Completed -= OnCompleted;
            if (skills != null)
            {
                skills.RecipeFinished -= OnRecipeFinished;
            }
            if (builder != null)
            {
                builder.Placed -= OnPlaced;
            }
            if (merchant != null)
            {
                merchant.Sold -= OnSold;
            }
            if (parcels != null)
            {
                parcels.Bought -= OnBought;
            }
            if (carver != null)
            {
                carver.Made -= OnFlatRock;
            }
            if (rest != null)
            {
                rest.Rested -= OnRested;
            }
        }

        private void Update()
        {
            if (Log.Frozen || Time.unscaledTime < nextCheck)
            {
                return;
            }
            nextCheck = Time.unscaledTime + CheckInterval;
            CheckInventory();
            if (wallet != null && wallet.Wallet != null && wallet.Wallet.Coins >= FirstCoinGoal)
            {
                Log.Complete("coins-1k");
            }
            if (parcels != null && parcels.Parcels != null && parcels.Parcels.Owned.Count >= LandlordParcels)
            {
                Log.Complete("landlord");
            }
            if (wallet != null && wallet.Wallet != null && wallet.Wallet.Coins >= CoinGoal)
            {
                Log.Complete("coins");
            }
            if (journal != null && HasFoundOre())
            {
                Log.Complete("first-ore");
            }
        }

        // What the player carries now, by item id.
        private void CheckInventory()
        {
            Inventory items = inventory != null ? inventory.Inventory : null;
            if (items == null)
            {
                return;
            }
            carried.Clear();
            bool carriesOre = false;
            for (int i = 0; i < items.SlotCount; i++)
            {
                ItemStack stack = items[i];
                if (!stack.IsEmpty && stack.Item != null && !string.IsNullOrEmpty(stack.Item.Id))
                {
                    carried.Add(stack.Item.Id);
                    carriesOre |= HoldsOre(stack);
                    // A clay furnace made well enough counts once it's made (GL296), not only when it's placed.
                    if (stack.Item.Id == "clay-furnace" && stack.Quality > FurnaceQualityGoal)
                    {
                        Log.Complete("clay-furnace");
                    }
                }
            }
            // Any amount of ore counts, a part of one included (0.56 of cassiterite gathered by hand).
            if (carriesOre)
            {
                Log.Complete("first-ore");
            }
            if (carried.Contains("stone"))
            {
                Log.Complete("pick-up-stone");
            }
            if (carried.Contains("hand-axe"))
            {
                Log.Complete("hand-axe");
            }
            if (carried.Contains("wood") || carried.Contains("maple-wood"))
            {
                Log.Complete("gather-wood");
            }
            if (carried.Contains("gold-ore") || carried.Contains("gold-bun") || carried.Contains("gold-ingot"))
            {
                Log.Complete("find-gold");
            }
            bool all = true;
            foreach (string ingot in Ingots)
            {
                all &= carried.Contains(ingot);
            }
            if (all)
            {
                Log.Complete("collect-all");
            }
        }

        // A stack of ore, however little of it (a part item counts): the item an ore drops, an unidentified "? ore", or
        // crushed ore. Not ground that only has a trace of ore mixed in.
        private static bool HoldsOre(ItemStack stack)
        {
            ItemDefinition item = stack.Item;
            if (item.HidesContents || (item.Id.StartsWith("crushed-") && item.Id != "crushed-stone"))
            {
                return true;
            }
            if (stack.Contents == null)
            {
                return false;
            }
            foreach (Content part in stack.Contents.Parts)
            {
                if (part.Material != null && part.Material.Category == VoxelMaterialCategory.Ore && part.Material.FinalDrop == item)
                {
                    return true;
                }
            }
            return false;
        }

        // Any ore in the mining journal: known or not, the first ore has been mined.
        private bool HasFoundOre()
        {
            foreach (MiningJournal.Entry _ in journal.Journal.Entries)
            {
                return true;
            }
            return false;
        }

        private void OnRecipeFinished(Recipe recipe)
        {
            string made = recipe.Output.Item != null ? recipe.Output.Item.Id : null;
            if (recipe.Station == StationKind.FlatRock && made == "bronze-ingot")
            {
                Log.Complete("flat-rock-ingot");
            }
            if (recipe.Station == StationKind.FlatRock && made == "bronze-pick")
            {
                Log.Complete("flat-rock-pick");
            }
            if (made == null || !made.EndsWith("-bun"))
            {
                return;
            }
            Log.Complete("smelt-bun");
            if (made == "bronze-bun")
            {
                Log.Complete("bronze");
            }
            foreach (ItemAmount input in recipe.Inputs)
            {
                if (input.Item != null && input.Item.Id != null && input.Item.Id.StartsWith("crushed-") && input.Item.Id != "crushed-stone")
                {
                    Log.Complete("smelt-crushed");
                }
            }
        }

        // A rest of six hours or more that ends in the morning (GL297).
        private void OnRested(int hours)
        {
            var sky = FindAnyObjectByType<DayNightCycle>();
            float hour = sky != null ? sky.ClockHour : 7f;
            if (hours >= 6 && hour >= 4f && hour <= 11f)
            {
                Log.Complete("sleep");
            }
        }

        private void OnPlaced(PlacedObject placed)
        {
            string id = placed.Item != null ? placed.Item.Id : null;
            if (id == "campfire")
            {
                Log.Complete("campfire");
            }
            if (id == "clay-furnace" && placed.Quality > FurnaceQualityGoal)
            {
                Log.Complete("clay-furnace");
            }
        }

        private void OnSold(int count)
        {
            Log.Complete("sell");
        }

        private void OnBought(Vector2Int parcel)
        {
            Log.Complete("parcel");
        }

        private void OnFlatRock(IReadOnlyList<Vector3Int> top)
        {
            Log.Complete("flat-rock");
        }

        private void OnCompleted(QuestLog.Quest quest)
        {
            notice = $"Quest done: {quest.Title}";
            noticeUntil = Time.unscaledTime + NoticeSeconds;
        }

        int IGuiDrawer.GuiDepth => 0;

        void IGuiDrawer.DrawGui()
        {
            GameUi.Apply();
            if (!Log.Frozen && notice != null && Time.unscaledTime < noticeUntil)
            {
                JournalBook.Notice(notice);
            }
        }
    }
}
