using System;
using System.Collections.Generic;
using System.Linq;
using Clube.Core;
using UnityEditor;

namespace Clube.Debug.Editor
{
    /// <summary>
    /// The balance table of every item (GL922): one row per <see cref="ItemDefinition"/>, one column per fact, each read
    /// from the live definitions, recipes and prices in <see cref="ItemTableSources"/>. A column is a header and a
    /// function of the item, so a new fact is one line in <see cref="Columns"/>. Where an item is made in several ways
    /// (station recipes, then work on a boulder: <see cref="ItemWay"/>), the recipe columns list them in the same order,
    /// split by " | ".
    /// </summary>
    public sealed class ItemTable
    {
        private const string RecipeSplit = " | ";

        private readonly ItemTableSources sources;
        private readonly List<(string Header, Func<ItemDefinition, string> Cell)> columns;

        public ItemTable(ItemTableSources sources)
        {
            this.sources = sources;
            columns = Columns();
        }

        /// <summary>The headers, then one row per item.</summary>
        public IEnumerable<IReadOnlyList<string>> Rows()
        {
            yield return columns.Select(column => column.Header).ToList();
            foreach (ItemDefinition item in sources.Items)
            {
                yield return columns.Select(column => column.Cell(item)).ToList();
            }
        }

        private List<(string, Func<ItemDefinition, string>)> Columns()
        {
            return new List<(string, Func<ItemDefinition, string>)>
            {
                ("Name", item => item.DisplayName),
                ("Id", item => item.Id),
                ("Type", item => item.Type.ToString()),
                ("Definition", item => Kind(item)),
                ("Stack size", item => item.MaxStack.ToString()),
                ("Unit volume", item => CsvText.Number(item.UnitVolume, "0.###")),
                ("Value (coins each)", item => sources.TryGetValue(item, out float each) ? CsvText.Number(each, "0.###") : ""),
                ("Price list entry", PriceEntry),
                ("Shop selling prices", ShopPrices),
                ("Recipe inputs value (coins each)", item => PerWay(item, way => way.InputsValue)),
                ("Recipe inputs", item => PerWay(item, way => way.Inputs)),
                ("Recipe output count", item => PerWay(item, way => way.OutputCount)),
                ("Station", item => PerWay(item, way => way.Station)),
                ("Work", item => PerWay(item, way => way.Work)),
                ("Skill unlock", item => PerWay(item, way => way.Unlock)),
                ("Experience", item => PerWay(item, way => way.Experience)),
                ("Recipe quality factor", item => PerWay(item, way => way.QualityFactor)),
                ("Starting durability", item => PerWay(item, way => way.StartingDurability)),
                ("Gathered from", GatheredFrom),
                ("Gathered quality", item => CsvText.Number(item.GatheredQuality)),
                ("Durability (hits; bow: shots)", item => item is ToolDefinition tool ? Durability(tool) : ""),
                ("Durability range (quality 0.6-2)", item => item is ToolDefinition tool ? DurabilityRange(tool) : ""),
                ("Tool tier", item => item is ToolDefinition tool ? tool.Tier.ToString() : ""),
                ("Efficiency", item => item is ToolDefinition tool ? CsvText.Number(tool.Efficiency) : ""),
                ("Impact area", item => item is ToolDefinition tool ? ImpactArea(tool) : ""),
                ("Reach scale", item => item is ToolDefinition tool ? CsvText.Number(tool.ReachScale) : ""),
                ("Power (hardness per hit)", item => item is ToolDefinition tool ? CsvText.Number(tool.Power) : ""),
                ("Hits per second", item => item is ToolDefinition tool ? CsvText.Number(tool.HitsPerSecond) : ""),
                ("Damage dealt", Damage),
                ("Damage per second", DamagePerSecond),
                ("Hits to break (by material)", item => item is ToolDefinition tool ? HitsToBreak(tool) : ""),
                ("Repair", item => item is ToolDefinition tool ? Repair(tool) : ""),
                ("Bow range (m)", item => item is BowDefinition bow ? CsvText.Number(bow.Range) : ""),
                ("Arrow speed (m/s)", item => item is BowDefinition bow ? CsvText.Number(bow.ArrowSpeed) : ""),
                ("Fuel burn (s)", item => item.IsFuel ? CsvText.Number(item.BurnSeconds) : ""),
                ("Fuel quality", item => item.IsFuel ? CsvText.Number(item.FuelQuality) : ""),
                ("Other", Other),
                ("Asset", item => AssetDatabase.GetAssetPath(item)),
            };
        }

        private static string Kind(ItemDefinition item)
        {
            string name = item.GetType().Name;
            return name.EndsWith("Definition") && name != nameof(ItemDefinition) ? name.Substring(0, name.Length - "Definition".Length) : "Item";
        }

        private string PriceEntry(ItemDefinition item)
        {
            if (sources.Prices == null || !sources.Prices.TryGetLot(item, out int coins, out int lot))
            {
                return "not bought";
            }
            return lot == 1 ? $"{coins} per item" : $"{coins} per {lot}";
        }

        private string ShopPrices(ItemDefinition item)
        {
            if (sources.Prices == null)
            {
                return "";
            }
            var offers = new List<string>();
            foreach (ShopSpecialty shop in sources.Shops)
            {
                foreach (ItemPrice offer in shop.Offers(sources.Prices))
                {
                    if (offer.Item == item)
                    {
                        offers.Add(offer.Lot == 1 ? $"{shop.ShopName} {offer.Coins}" : $"{shop.ShopName} {offer.Coins} per {offer.Lot}");
                    }
                }
            }
            return string.Join("; ", offers);
        }

        // What the inputs of a recipe are worth at the price list, per item made: the cost side of the value.
        private string InputsValue(Recipe recipe)
        {
            float total = 0f;
            foreach (ItemAmount input in recipe.Inputs)
            {
                ItemDefinition priced = input.Group != null ? input.Group.First : input.Item;
                if (!sources.TryGetValue(priced, out float each))
                {
                    return "?";
                }
                total += each * input.Count;
            }
            return CsvText.Number(total / Math.Max(1, recipe.Output.Count), "0.###");
        }

        // One cell listing every way the item is made; empty when none of them has anything to say.
        private string PerWay(ItemDefinition item, Func<ItemWay, string> cell)
        {
            List<string> cells = sources.RecipesFor(item).Select(Way).Concat(sources.BoulderWaysFor(item))
                .Select(way => cell(way) ?? "").ToList();
            return cells.All(text => text.Length == 0) ? "" : string.Join(RecipeSplit, cells);
        }

        private ItemWay Way(ItemRecipe use)
        {
            Recipe recipe = use.Recipe;
            return new ItemWay
            {
                Inputs = Inputs(recipe),
                InputsValue = InputsValue(recipe),
                OutputCount = recipe.Output.Count.ToString(),
                Station = StationNames(use),
                Work = Work(recipe),
                Unlock = Unlock(recipe),
                Experience = recipe.ExperienceSkill == SkillType.None
                    ? "" : $"{recipe.ExperienceSkill} {CsvText.Number(recipe.Experience)}",
                QualityFactor = CsvText.Number(recipe.QualityFactor),
            };
        }

        private static string Inputs(Recipe recipe)
        {
            return string.Join(" + ", recipe.Inputs.Where(input => input.IsSet)
                .Select(input => $"{input.Count} {(input.Group != null ? "any " + input.Group.DisplayName : input.Item.DisplayName)}"));
        }

        private string StationNames(ItemRecipe use)
        {
            string names = string.Join(" or ", sources.Stations.StationsFor(use.Listed));
            return names.Length > 0 ? names : $"{use.Recipe.Station} (no station lists it)";
        }

        private static string Work(Recipe recipe)
        {
            string work = recipe.Work == RecipeWork.Strikes
                ? $"{CsvText.Number(recipe.Amount)} strikes"
                : $"{CsvText.Number(recipe.Amount)} s";
            return recipe.Extracts != null ? $"{work}, extracts {recipe.Extracts.DisplayName} (typical grade {CsvText.Number(recipe.TypicalGrade)})" : work;
        }

        private static string Unlock(Recipe recipe)
        {
            return recipe.UnlockSkill == SkillType.None || recipe.UnlockLevel <= 0 ? "none" : $"{recipe.UnlockSkill} {recipe.UnlockLevel}";
        }

        private string GatheredFrom(ItemDefinition item)
        {
            return string.Join("; ", sources.Materials.Where(material => material.Drop == item).Select(material => material.DisplayName));
        }

        private static string Durability(ToolDefinition tool)
        {
            int hits = tool.HitsAtQuality(1f);
            return hits > 0 ? hits.ToString() : "never wears";
        }

        private static string DurabilityRange(ToolDefinition tool)
        {
            int low = tool.HitsAtQuality(ToolDurability.DefaultByGrade[0]);
            int high = tool.HitsAtQuality(ItemStack.MaxQuality);
            return high > 0 ? $"{low}-{high}" : "";
        }

        private static string ImpactArea(ToolDefinition tool)
        {
            string area = $"{tool.ImpactSize}x{tool.ImpactSize}x{tool.ImpactSize} {tool.ImpactShape}";
            if (tool.AimedOnly)
            {
                area += ", aimed voxel only";
            }
            if (tool.WideOn != ReachOn.Anything)
            {
                area += $", wide on {tool.WideOn}";
            }
            return area;
        }

        private static string Damage(ItemDefinition item)
        {
            switch (item)
            {
                case ArrowDefinition arrow:
                    return CsvText.Number(arrow.Damage);
                case BowDefinition _:
                    return "by arrow";
                case ToolDefinition tool:
                    return CsvText.Number(WeaponFacts.MeleeDamage(tool));
                default:
                    return "";
            }
        }

        private static string DamagePerSecond(ItemDefinition item)
        {
            return item is ToolDefinition tool && !(item is BowDefinition)
                ? CsvText.Number(WeaponFacts.MeleeDamage(tool) * tool.HitsPerSecond)
                : "";
        }

        // Grouped by hits so a stone pick reads "4: Granite, Stone; 8: Copper ore" rather than one entry per material.
        private string HitsToBreak(ToolDefinition tool)
        {
            var byHits = new SortedDictionary<int, List<string>>();
            foreach (VoxelMaterial material in sources.Materials)
            {
                if (material.IsWorktop || !tool.CanWork(material) || !tool.HitsFor(material, out int hits) || hits <= 0)
                {
                    continue;
                }
                if (!byHits.TryGetValue(hits, out List<string> names))
                {
                    names = new List<string>();
                    byHits[hits] = names;
                }
                names.Add(material.DisplayName);
            }
            string listed = string.Join("; ", byHits.Select(pair => $"{pair.Key}: {string.Join(", ", pair.Value)}"));
            return listed.Length > 0 ? listed : tool.Chisels ? "chisels" : "power against hardness";
        }

        private static string Repair(ToolDefinition tool)
        {
            return tool.RepairItem == null
                ? ""
                : $"{tool.RepairItem.DisplayName}: +{CsvText.Number(tool.RepairShare * 100f, "0")}% hits each, {CsvText.Number(tool.WearLostPerRepair * 100f, "0")}% lost";
        }

        private static string Other(ItemDefinition item)
        {
            var facts = new List<string>();
            switch (item)
            {
                case TorchDefinition torch:
                    facts.Add($"burns {CsvText.Number(torch.LifeSeconds)} s{(torch.IsLit ? " (lit)" : "")}");
                    break;
                case BucketDefinition bucket:
                    facts.Add($"holds {bucket.Capacity}");
                    break;
                case ConsumableDefinition food:
                    facts.Add($"{food.EffectName} for {CsvText.Number(food.EffectHours)} h");
                    break;
            }
            if (item.IsWorn)
            {
                facts.Add($"worn on {item.WornOn}, {item.OutfitPoints} outfit points");
            }
            if (item.Upgrade.IsUpgrade)
            {
                facts.Add($"upgrades {item.Upgrade.Station} strikes x{CsvText.Number(item.Upgrade.StrikePower)}");
            }
            if (item.IngotForm != null)
            {
                facts.Add($"ingot form {item.IngotForm.DisplayName}");
            }
            if (item.QualityAsGrade)
            {
                facts.Add("quality shown as grade");
            }
            return string.Join("; ", facts);
        }
    }
}
