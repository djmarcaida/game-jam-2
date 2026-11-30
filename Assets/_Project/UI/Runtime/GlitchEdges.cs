using UnityEngine;
using UnityEngine.UI;

namespace KnownIssues.UI
{
    /// <summary>
    /// Glitch particles that crawl along the screen edges. They appear only on FAKE screens: one of the
    /// honest tells. Built from UI images so they draw on an overlay canvas; P4's particle prefab can be
    /// added on top through GameUI's Glitch Edge Prefab slot.
    /// </summary>
    public sealed class GlitchEdges : MonoBehaviour
    {
        const int Count = 56;
        static readonly Color[] Palette =
        {
            new Color(1f, 0.1f, 0.85f, 0.9f),
            new Color(0.1f, 1f, 0.95f, 0.9f),
            new Color(0.4f, 1f, 0.2f, 0.9f),
            new Color(1f, 1f, 1f, 0.8f)
        };

        Particle[] particles;
        RectTransform area;

        public void Build()
        {
            area = Retro.Stretch((RectTransform)transform);
            particles = new Particle[Count];
            for (int i = 0; i < Count; i++)
            {
                Image image = Retro.Panel("Glitch", area, Color.clear);
                RectTransform rect = image.rectTransform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.zero;
                particles[i] = new Particle { Image = image, Rect = rect };
                Respawn(ref particles[i], true);
            }
        }

        void Update()
        {
            if (particles == null)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;
            Vector2 size = area.rect.size;
            for (int i = 0; i < particles.Length; i++)
            {
                ref Particle p = ref particles[i];
                p.Life -= dt;
                if (p.Life <= 0f)
                {
                    Respawn(ref p, false);
                }

                p.Along += p.Speed * dt;
                if (Random.value < 0.04f)
                {
                    p.Along += Random.Range(-0.05f, 0.05f); // jitter: crawling, not sliding
                }

                p.Along = Mathf.Repeat(p.Along, 1f);
                p.Rect.anchoredPosition = EdgePoint(p.Edge, p.Along, p.Inset, size);
                bool blink = Random.value < 0.12f;
                Color c = p.Color;
                c.a *= blink ? 0.15f : Mathf.Clamp01(p.Life * 2f);
                p.Image.color = c;
            }
        }

        static Vector2 EdgePoint(int edge, float along, float inset, Vector2 size) => edge switch
        {
            0 => new Vector2(along * size.x, size.y - inset),
            1 => new Vector2(size.x - inset, along * size.y),
            2 => new Vector2(along * size.x, inset),
            _ => new Vector2(inset, along * size.y)
        };

        static void Respawn(ref Particle p, bool first)
        {
            p.Edge = Random.Range(0, 4);
            p.Along = Random.value;
            p.Inset = Random.Range(2f, 26f) * (Random.value < 0.2f ? 2.5f : 1f);
            p.Speed = Random.Range(-0.35f, 0.35f);
            p.Life = Random.Range(0.3f, 1.6f) * (first ? Random.value : 1f);
            p.Color = Palette[Random.Range(0, Palette.Length)];
            float w = Random.Range(4f, 22f);
            float h = Random.Range(3f, 9f);
            bool vertical = p.Edge % 2 == 1;
            p.Rect.sizeDelta = vertical ? new Vector2(h, w) : new Vector2(w, h);
        }

        struct Particle
        {
            public Image Image;
            public RectTransform Rect;
            public int Edge;
            public float Along;
            public float Inset;
            public float Speed;
            public float Life;
            public Color Color;
        }
    }
}
