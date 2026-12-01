using System.Collections.Generic;
using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// Small low-poly models of items lying on a shop counter (GL403), made in code by what the item is: ingots, buns, ore
    /// lumps, logs and tools lying flat, anything else a little crate. Coloured by the metal or material the name names.
    /// Origin on the counter at the item's centre.
    /// </summary>
    public static class DisplayItemMeshes
    {
        private static readonly Color Wood = new Color(0.45f, 0.31f, 0.18f);
        private static readonly Color Stone = new Color(0.5f, 0.5f, 0.52f);
        private static readonly Dictionary<ItemDefinition, Mesh> Cache = new Dictionary<ItemDefinition, Mesh>();

        /// <summary>The model of an item, made once and shared.</summary>
        public static Mesh For(ItemDefinition item)
        {
            if (item == null)
            {
                return null;
            }
            if (!Cache.TryGetValue(item, out Mesh mesh) || mesh == null)
            {
                mesh = Build(item);
                Cache[item] = mesh;
            }
            return mesh;
        }

        /// <summary>The colour of the metal or material an item's name names.</summary>
        public static Color ColourOf(string name)
        {
            name = name.ToLowerInvariant();
            if (name.Contains("gold")) return new Color(0.95f, 0.75f, 0.25f);
            if (name.Contains("silver")) return new Color(0.82f, 0.84f, 0.88f);
            if (name.Contains("bronze")) return new Color(0.72f, 0.46f, 0.2f);
            if (name.Contains("copper") || name.Contains("chalcopyrite")) return new Color(0.8f, 0.45f, 0.25f);
            if (name.Contains("malachite")) return new Color(0.25f, 0.6f, 0.4f);
            if (name.Contains("tin") || name.Contains("cassiterite")) return new Color(0.55f, 0.52f, 0.48f);
            if (name.Contains("charcoal")) return new Color(0.12f, 0.11f, 0.1f);
            // Iron and steel, their two ores and coal (GL621-GL624); charcoal is caught above, before "coal".
            if (name == "bone") return new Color(0.88f, 0.84f, 0.73f);
            if (name.Contains("flint")) return new Color(0.4f, 0.44f, 0.5f); // GL906: bluish grey
            if (name.Contains("steel")) return new Color(0.7f, 0.74f, 0.8f);
            if (name.Contains("magnetite")) return new Color(0.15f, 0.21f, 0.33f);
            if (name.Contains("hematite")) return new Color(0.55f, 0.2f, 0.16f);
            if (name.Contains("iron")) return new Color(0.45f, 0.46f, 0.5f);
            if (name.Contains("coal")) return new Color(0.1f, 0.1f, 0.11f);
            if (name.Contains("maple")) return new Color(0.6f, 0.35f, 0.2f);
            if (name.Contains("oak")) return new Color(0.7f, 0.53f, 0.33f);
            if (name.Contains("wood") || name.Contains("stick")) return Wood;
            if (name.Contains("clay") || name.Contains("brick")) return new Color(0.68f, 0.38f, 0.26f);
            return Stone;
        }

        private static Mesh Build(ItemDefinition item)
        {
            var model = new LowPolyMeshBuilder();
            string name = item.DisplayName.ToLowerInvariant();
            Color colour = ColourOf(name);
            if (item is ToolDefinition tool)
            {
                Tool(model, tool, name);
            }
            else if (item is ArrowDefinition arrow)
            {
                // GL904: a few arrows lying side by side, points to +x.
                for (int i = 0; i < 3; i++)
                {
                    float z = (i - 1) * 0.025f, y = 0.008f;
                    model.Prism(new Vector3(-0.3f, y, z), new Vector3(0.28f, y, z), 0.0065f, 0.0065f, 5, arrow.ShaftTint);
                    model.Diamond(new Vector3(0.3f, y, z), new Vector3(0.03f, 0.004f, 0.012f), arrow.TipTint);
                    model.Box(new Vector3(-0.25f, y, z), new Vector3(0.1f, 0.002f, 0.02f), Quaternion.identity, new Color(0.9f, 0.88f, 0.84f));
                }
            }
            else if (item.IconShape == ItemIconShape.Arrowhead)
            {
                // GL904: a little pile of flat points.
                for (int i = 0; i < 3; i++)
                {
                    model.Diamond(new Vector3((i - 1) * 0.04f, 0.006f, (i % 2) * 0.03f), new Vector3(0.012f, 0.005f, 0.025f), item.IconTint * (0.92f + i * 0.06f));
                }
            }
            else if (name.Contains("ingot"))
            {
                // A trapezoid bar, wider at the base.
                model.Box(new Vector3(0f, 0.035f, 0f), new Vector3(0.22f, 0.07f, 0.09f), Quaternion.identity, colour);
                model.Box(new Vector3(0f, 0.075f, 0f), new Vector3(0.18f, 0.02f, 0.07f), Quaternion.identity, colour * 1.1f);
            }
            else if (name.Contains("bloom"))
            {
                // GL876: a lumpy, dark, pitted mass, a few fused lumps.
                Color iron = colour * 0.75f;
                model.Diamond(new Vector3(0f, 0.045f, 0f), new Vector3(0.075f, 0.045f, 0.065f), iron);
                model.Diamond(new Vector3(0.045f, 0.06f, 0.025f), new Vector3(0.045f, 0.035f, 0.04f), iron * 0.9f);
                model.Diamond(new Vector3(-0.04f, 0.04f, -0.03f), new Vector3(0.045f, 0.035f, 0.045f), iron * 1.08f);
                model.Diamond(new Vector3(0.01f, 0.085f, -0.01f), new Vector3(0.012f, 0.008f, 0.012f), iron * 0.3f);
                model.Diamond(new Vector3(-0.05f, 0.07f, 0.02f), new Vector3(0.01f, 0.008f, 0.01f), iron * 0.3f);
            }
            else if (name.Contains("bun") || name.Contains("button"))
            {
                model.Prism(new Vector3(0f, 0f, 0f), new Vector3(0f, 0.06f, 0f), 0.08f, 0.05f, 8, colour);
            }
            else if (name.Contains("ore") || name.Contains("cassiterite") || name.Contains("chalcopyrite") || name.Contains("malachite")
                || name.Contains("magnetite") || name.Contains("hematite") || name == "coal")
            {
                Color rock = Color.Lerp(Stone, colour, name.Contains("crushed") ? 0.5f : 0.7f);
                model.Diamond(new Vector3(0f, 0.06f, 0f), new Vector3(0.08f, 0.06f, 0.07f), rock);
                model.Diamond(new Vector3(0.09f, 0.04f, 0.04f), new Vector3(0.05f, 0.04f, 0.05f), rock * 0.9f);
            }
            else if (name.Contains("boards"))
            {
                // A short stack of sawn planks (GL411).
                for (int i = 0; i < 3; i++)
                {
                    model.Box(new Vector3(0f, 0.025f + i * 0.05f, (i - 1) * 0.01f), new Vector3(0.4f, 0.045f, 0.11f), Quaternion.Euler(0f, i * 4f, 0f), colour * (0.95f + i * 0.04f));
                }
            }
            else if (name.Contains("wood") || name.Contains("charcoal"))
            {
                model.Prism(new Vector3(-0.15f, 0.06f, 0f), new Vector3(0.15f, 0.06f, 0f), 0.06f, 0.055f, 6, colour);
            }
            else if (name == "bone")
            {
                // GL877: a shaft lying down with a pair of knobs at each end.
                model.Prism(new Vector3(-0.1f, 0.025f, 0f), new Vector3(0.1f, 0.025f, 0f), 0.02f, 0.02f, 6, colour);
                foreach (float side in new[] { -1f, 1f })
                {
                    model.Diamond(new Vector3(side * 0.125f, 0.028f, 0.015f), new Vector3(0.028f, 0.026f, 0.026f), colour * 1.05f);
                    model.Diamond(new Vector3(side * 0.125f, 0.028f, -0.015f), new Vector3(0.028f, 0.026f, 0.026f), colour * 0.95f);
                }
            }
            else if (name.Contains("stick"))
            {
                model.Prism(new Vector3(-0.2f, 0.02f, -0.02f), new Vector3(0.2f, 0.02f, 0.02f), 0.015f, 0.012f, 5, colour);
                model.Prism(new Vector3(-0.2f, 0.02f, 0.04f), new Vector3(0.18f, 0.02f, 0.06f), 0.014f, 0.012f, 5, colour * 0.9f);
            }
            else if (name.Contains("torch"))
            {
                model.Prism(new Vector3(-0.17f, 0.02f, 0f), new Vector3(0.12f, 0.02f, 0f), 0.016f, 0.016f, 5, Wood);
                model.Prism(new Vector3(0.1f, 0.025f, 0f), new Vector3(0.19f, 0.025f, 0f), 0.03f, 0.025f, 6, new Color(0.12f, 0.11f, 0.1f));
            }
            else
            {
                model.Box(new Vector3(0f, 0.08f, 0f), new Vector3(0.16f, 0.16f, 0.16f), Quaternion.identity, Wood);
                model.Box(new Vector3(0f, 0.161f, 0f), new Vector3(0.1f, 0.002f, 0.1f), Quaternion.identity, colour);
            }
            return model.Make($"Display {item.DisplayName}");
        }

        // A tool lying on its side: the handle along x, its head at +x.
        private static void Tool(LowPolyMeshBuilder model, ToolDefinition tool, string name)
        {
            Color head = HeldToolMeshes.HeadColourOf(tool);
            float y = 0.025f;
            switch (HeldToolMeshes.ShapeOf(tool))
            {
                case HeldShape.HandAxe:
                    // GL875: lying on a face, butt to -x, point to +x.
                    HeldToolMeshes.AddHandAxe(model, Matrix4x4.TRS(new Vector3(-HeldToolMeshes.HandAxeLength * 0.5f, HeldToolMeshes.HandAxeLength * 0.13f, 0f),
                        Quaternion.LookRotation(Vector3.up, Vector3.right), Vector3.one), head);
                    return;
                case HeldShape.Shovel:
                    model.Prism(new Vector3(-0.35f, y, 0f), new Vector3(0.15f, y, 0f), 0.017f, 0.016f, 5, Wood);
                    model.Box(new Vector3(0.24f, 0.012f, 0f), new Vector3(0.2f, 0.012f, 0.16f), Quaternion.identity, head);
                    return;
                case HeldShape.Chisel:
                    model.Prism(new Vector3(-0.12f, 0.02f, 0f), new Vector3(0.02f, 0.02f, 0f), 0.02f, 0.02f, 6, Wood);
                    model.Box(new Vector3(0.08f, 0.012f, 0f), new Vector3(0.12f, 0.012f, 0.035f), Quaternion.identity, head);
                    return;
                case HeldShape.Flute:
                    // GL932: lying along x, its finger holes up.
                    Color fluteWood = ((FluteDefinition)tool).WoodTint;
                    model.Prism(new Vector3(-0.23f, 0.016f, 0f), new Vector3(0.23f, 0.016f, 0f), 0.014f, 0.013f, 8, fluteWood);
                    for (int i = 0; i < 6; i++)
                    {
                        model.Box(new Vector3(-0.05f + i * 0.035f, 0.029f, 0f), new Vector3(0.008f, 0.004f, 0.008f), Quaternion.identity, new Color(0.12f, 0.11f, 0.1f));
                    }
                    return;
                case HeldShape.CarvingKnife:
                    model.Prism(new Vector3(-0.1f, 0.02f, 0f), new Vector3(0.02f, 0.02f, 0f), 0.019f, 0.018f, 6, Wood);
                    model.Box(new Vector3(0.07f, 0.012f, 0f), new Vector3(0.1f, 0.01f, 0.035f), Quaternion.identity, head);
                    return;
                case HeldShape.Bow:
                    // GL904: lying flat, its limbs bowed toward -z and the string straight across.
                    Color bowWood = ((BowDefinition)tool).WoodTint;
                    for (int i = 0; i < 6; i++)
                    {
                        float t0 = i / 6f * 2f - 1f, t1 = (i + 1) / 6f * 2f - 1f;
                        model.Prism(new Vector3(t0 * 0.6f, y, -0.11f * t0 * t0), new Vector3(t1 * 0.6f, y, -0.11f * t1 * t1),
                            Mathf.Lerp(0.02f, 0.009f, Mathf.Abs(t0)), Mathf.Lerp(0.02f, 0.009f, Mathf.Abs(t1)), 5, bowWood);
                    }
                    model.Prism(new Vector3(-0.6f, y, -0.11f), new Vector3(0.6f, y, -0.11f), 0.003f, 0.003f, 3, new Color(0.86f, 0.82f, 0.7f));
                    return;
                case HeldShape.Spear:
                    model.Prism(new Vector3(-0.45f, y, 0f), new Vector3(0.4f, y, 0f), 0.015f, 0.014f, 5, Wood);
                    model.Diamond(new Vector3(0.48f, y, 0f), new Vector3(0.1f, 0.02f, 0.03f), head);
                    return;
                default:
                    // Picks, hatchets and hammers: a handle with a head across its end.
                    model.Prism(new Vector3(-0.25f, y, 0f), new Vector3(0.2f, y, 0f), 0.017f, 0.015f, 5, Wood);
                    bool pick = name.Contains("pick");
                    model.Box(new Vector3(0.21f, 0.03f, pick ? 0f : 0.04f), new Vector3(0.05f, 0.05f, pick ? 0.34f : 0.14f), Quaternion.identity, head);
                    return;
            }
        }
    }
}
