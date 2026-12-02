using System.Collections.Generic;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// A health bar over each animal that was hit lately (GL965): its health left and in all as a number on the bar, and the
    /// damage of each hit that lands (a tool's blow or an arrow) rising off it for a moment. A bar shows for a while after
    /// the last hit and goes once the animal is dead. <see cref="AnimalHerds"/> adds it beside itself.
    /// </summary>
    public class AnimalHealthBars : MonoBehaviour, IGuiDrawer
    {
        // Seconds a bar stays after the last hit, and after a kill.
        private const float ShowSeconds = 8f;
        private const float DeadSeconds = 1.5f;

        // Seconds a damage number rises, and how far (GUI points).
        private const float NumberSeconds = 1.1f;
        private const float NumberRise = 40f;

        // Bars further off than this are not drawn.
        private const float MaxDistance = 80f;

        private const float BarWidth = 90f;
        private const float BarHeight = 14f;

        private sealed class Shown
        {
            public float LastHit;
            public float DiedAt = -1f;
            public readonly List<Number> Numbers = new List<Number>();
        }

        private struct Number
        {
            public string Text;
            public float Born;
            public float Drift;
        }

        private readonly Dictionary<Animal, Shown> shown = new Dictionary<Animal, Shown>();
        private readonly List<Animal> gone = new List<Animal>();
        private GUIStyle barStyle;
        private GUIStyle numberStyle;

        private void OnEnable()
        {
            Animal.Wounded += OnWounded;
            GuiHost.Add(this);
        }

        private void OnDisable()
        {
            Animal.Wounded -= OnWounded;
            GuiHost.Remove(this);
            shown.Clear();
        }

        private void OnWounded(Animal animal, float damage)
        {
            if (!shown.TryGetValue(animal, out Shown entry))
            {
                entry = new Shown();
                shown[animal] = entry;
            }
            float now = Time.time;
            entry.LastHit = now;
            if (animal.Brain != null && animal.Brain.IsDead && entry.DiedAt < 0f)
            {
                entry.DiedAt = now;
            }
            entry.Numbers.Add(new Number
            {
                Text = $"-{Format(damage)}",
                Born = now,
                Drift = (entry.Numbers.Count % 3 - 1) * 14f,
            });
        }

        /// <summary>Health or damage as the bar shows it: whole above 10, else to a tenth ("22", "4.5").</summary>
        public static string Format(float amount)
        {
            return amount >= 10f || Mathf.Approximately(amount, Mathf.Round(amount)) ? Mathf.Round(amount).ToString("0") : amount.ToString("0.#");
        }

        int IGuiDrawer.GuiDepth => -50;

        void IGuiDrawer.DrawGui()
        {
            if (shown.Count == 0 || Event.current.type != EventType.Repaint)
            {
                return;
            }
            Camera camera = Camera.main;
            float now = Time.time;
            gone.Clear();
            foreach (KeyValuePair<Animal, Shown> pair in shown)
            {
                Animal animal = pair.Key;
                Shown entry = pair.Value;
                entry.Numbers.RemoveAll(n => now - n.Born >= NumberSeconds);
                bool expired = entry.DiedAt >= 0f ? now - entry.DiedAt > DeadSeconds : now - entry.LastHit > ShowSeconds;
                if (animal == null || animal.Brain == null || (expired && entry.Numbers.Count == 0))
                {
                    gone.Add(animal);
                    continue;
                }
                if (camera != null)
                {
                    Draw(camera, animal, entry, now, expired);
                }
            }
            foreach (Animal animal in gone)
            {
                shown.Remove(animal);
            }
        }

        private void Draw(Camera camera, Animal animal, Shown entry, float now, bool barExpired)
        {
            Vector3 top = animal.transform.position + Vector3.up * (animal.Species.ShoulderHeight * 1.25f + 0.25f);
            Vector3 screen = camera.WorldToScreenPoint(top);
            if (screen.z <= 0f || screen.z > MaxDistance)
            {
                return;
            }
            Vector2 at = GUIUtility.ScreenToGUIPoint(new Vector2(screen.x, Screen.height - screen.y));
            barStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = GameUi.Font(11),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white },
            };
            numberStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = GameUi.Font(18),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(1f, 0.35f, 0.25f) },
            };
            Color previous = GUI.color;
            if (!barExpired)
            {
                float max = Mathf.Max(1f, animal.Species.Health);
                float health = Mathf.Clamp(animal.Brain.Health, 0f, max);
                var bar = new Rect(at.x - BarWidth * 0.5f, at.y - BarHeight, BarWidth, BarHeight);
                GUI.color = new Color(0f, 0f, 0f, 0.7f);
                GUI.DrawTexture(new Rect(bar.x - 1f, bar.y - 1f, bar.width + 2f, bar.height + 2f), Texture2D.whiteTexture);
                float share = health / max;
                GUI.color = Color.Lerp(new Color(0.85f, 0.15f, 0.1f), new Color(0.3f, 0.85f, 0.25f), share);
                GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * share, bar.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GameUi.OutlinedLabel(bar, $"{Format(health)} / {Format(max)} HP", barStyle);
            }
            foreach (Number number in entry.Numbers)
            {
                float age = (now - number.Born) / NumberSeconds;
                GUI.color = new Color(1f, 1f, 1f, 1f - age * age);
                var rect = new Rect(at.x - 40f + number.Drift, at.y - BarHeight - 26f - NumberRise * age, 80f, 24f);
                GameUi.OutlinedLabel(rect, number.Text, numberStyle);
            }
            GUI.color = previous;
        }
    }
}
