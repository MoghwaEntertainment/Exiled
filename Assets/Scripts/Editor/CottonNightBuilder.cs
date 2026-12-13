using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Exiled.EditorTools
{
    static class CottonNightBuilder
    {
        const string Art = "Assets/Art/CottonNight/";

        static SpriteRenderer Paint(Transform parent, string name, float x, float y, float w, float h, int order)
        {
            string folder = name == "SolidCliff" || name == "Hill" ? "Assets/Art/CottonTrial/" : Art;
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(folder + name + ".png");
            if (!sprite) throw new InvalidDataException("스프라이트를 확인하세요. " + folder + name);
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = new Vector3(x, y, 0);
            t.localScale = new Vector3(w / sprite.bounds.size.x, h / sprite.bounds.size.y, 1);
            var sr = t.gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        internal static void Apply(Transform root, ExcelMapData map)
        {
            var view = root.GetComponentInChildren<Camera>();
            if (!view) throw new InvalidDataException("CottonNight 맵에는 시작점 10이 필요합니다.");
            Vector2 origin = new Vector2(Mathf.Max(8, map.SpawnX + 2.1f), map.SpawnY + 3.3f);
            var art = new GameObject("Cotton Night").transform;
            art.SetParent(root, false);
            // The project's player prefab uses URP Sprite-Lit-Default.
            var lightObject = new GameObject("Global Light 2D");
            lightObject.transform.SetParent(art, false);
            var light = lightObject.AddComponent<UnityEngine.Rendering.Universal.Light2D>();
            light.lightType = UnityEngine.Rendering.Universal.Light2D.LightType.Global;
            light.intensity = 1;
            Transform Layer(string name, float x, float y, float dx, float dy)
            {
                var t = new GameObject(name).transform;
                t.SetParent(art, false);
                var layer = t.gameObject.AddComponent<CottonParallax>();
                layer.view = view;
                layer.origin = origin;
                layer.offset = new Vector2(x, y);
                layer.distance = new Vector2(dx, dy);
                layer.coverSky = name == "Night";
                layer.Place();
                return t;
            }
            Paint(Layer("Night", 0, 0, 0, 0), "Sky", 0, 0, 19.55f, 11, -100);
            Paint(Layer("Lunar", -3.5f, 2.3f, .025f, .025f), "Moon", 0, 0, 2.1f, 2.1f, -90);
            Paint(Layer("Homestead", -.1f, -.83f, .16f, .1f), "Farm", 0, 0, 5.3f, 3.53f, -80)
                .color = new Color(.74f, .83f, 1f, 1f);

            void Field(float depth, float y, float width, int order, Color color)
            {
                var layer = Layer("Cotton " + order, 0, y, depth, depth * .55f);
                int n = Mathf.CeilToInt((map.Width * depth + 16) / width);
                for (int i = -n; i <= n; i++)
                {
                    var sr = Paint(layer, "Field", i * (width - .02f), 0, width, width / 4, order);
                    sr.flipX = (i & 1) != 0;
                    sr.color = color;
                }
            }
            Field(.32f, -2.55f, 13, -65, new Color(.56f, .69f, .94f));
            Field(.62f, -3.22f, 18, -50, new Color(.5f, .65f, .87f));

            // Keep the generated physics geometry; the drawings have their own pivots.
            foreach (var block in map.Blocks)
            {

                var tile = root.Find($"Tile {block.Type} ({block.X}, {block.Y})");
                tile.GetComponent<SpriteRenderer>().enabled = false;
                bool ground = block.Y == 0 && block.Type == 1 && block.Height <= 2;
                float center = block.X + block.Width * .5f;
                if (!ground && (block.Type != 1 || block.Height > 1))
                {
                    SolidFace(art, center, block.Y, block.Width, block.Height);
                    continue;
                }
                if (!ground)
                {
                    // Find the surface immediately below the middle of this ledge.
                    int baseY = 0;
                    foreach (var b in map.Blocks)
                        if (b.X <= center && b.X + b.Width > center && b.Y + b.Height <= block.Y)
                            baseY = Mathf.Max(baseY, b.Y + b.Height);
                    if (baseY == block.Y)
                    {
                        SolidFace(art, center, block.Y, block.Width, block.Height);
                        continue;
                    }
                    float height = (block.Y + block.Height - baseY + .18f) / .42f;
                    var hill = Paint(art, "Hill", center, baseY - .12f + .29f * height,
                        block.Width * 1.55f, height, -12);
                    hill.color = new Color(.68f, .77f, .93f, 1f);
                    hill.transform.localPosition += Vector3.forward * .65f;
                }
                int count = Mathf.Max(1, Mathf.RoundToInt(block.Width / (ground ? 8f : 5f)));
                float w = (float)block.Width / count;
                for (int i = 0; i < count; i++)
                {
                    float h = ground ? Mathf.Max(3.5f, block.Height * 1.85f) : 1.75f;
                    var sr = Paint(art, ground ? "Turf" : "Ledge", block.X + (i + .5f) * w,
                        block.Y + block.Height - h * (ground ? .08f : .035f),
                        ground ? w + .018f : w * 1.05f, h, 0);
                    sr.flipX = (i & 1) != 0;
                }
            }

            foreach (float edge in new[] { -.5f, map.Width + .5f })
            {
                var stop = new GameObject("Field boundary");
                stop.transform.SetParent(art, false);
                stop.transform.localPosition = new Vector3(edge, map.Height / 2f, 0);
                stop.AddComponent<BoxCollider2D>().size = new Vector2(1, map.Height + 10);
                stop.AddComponent<NonClimbable>();
            }

            var used = new HashSet<Vector2Int>();
            foreach (var row in map.DecorRows)
            {
                if (row.Key < 2 || !row.Value.TryGetValue(0, out var cell) || string.IsNullOrWhiteSpace(cell)) continue;
                var rect = ExcelMapImporter.Range(map, cell.Trim(), cell.Trim(), row.Key, "Decor");
                int x = rect.x, y = rect.y;
                bool Solid(int at) => map.Blocks.Exists(b => x >= b.X && x < b.X + b.Width && at >= b.Y && at < b.Y + b.Height);
                if (!used.Add(rect.position) || Solid(y) || !Solid(y - 1) || (map.SpawnX == x && map.SpawnY == y))
                    throw new InvalidDataException($"Decor!A{row.Key} — {cell}의 목화 위치가 중복되거나 바닥 위 빈칸이 아닙니다.");
                float size = .86f + .09f * ((x + y) % 4);
                var sr = Paint(art, "Cotton", x + .5f, y + .45f * size, size * .94f, size, 8);
                sr.flipX = (x & 1) != 0;
                var box = sr.gameObject.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = Vector2.Scale(sr.sprite.bounds.size, new Vector2(.61f, .91f));
                var plant = sr.gameObject.AddComponent<Breakable>();
                plant.pogoable = false;
                plant.health = .001f;
            }
            DepthPalette.Assign(root);
        }

        internal static void SolidFace(Transform parent, float x, float bottom, float width, float height)
        {
            // The first 11% of the opaque painting is grass above the contact line.
            float rise = height * .127f;
            Paint(parent, "SolidCliff", x, bottom + (height + rise) * .5f,
                width * 1.012f, height + rise, 1);
        }
    }
}
