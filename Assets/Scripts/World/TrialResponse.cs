using System.Collections;
using UnityEngine;

namespace Exiled
{
    // Lives outside the obstacle hierarchy: Breakable and PowerNode deactivate their targets.
    public sealed class TrialResponse : MonoBehaviour
    {
        public Breakable timber, stone;
        public PowerNode relay;
        public SpriteRenderer door, bark;
        public Sprite flame, shard;
        bool lit, shattered, opened;

        void LateUpdate()
        {
            if (!lit && timber && timber.IsBroken)
            {
                lit = true;
                StartCoroutine(Burn());
            }
            if (!shattered && stone && stone.IsBroken)
            {
                shattered = true;
                Scatter(stone.transform, false);
            }
            if (!opened && relay && relay.IsPowered)
            {
                opened = true;
                StartCoroutine(Lift());
            }
        }

        SpriteRenderer Draw(Sprite image, Vector3 position, float width, float height, int order)
        {
            var obj = new GameObject(image.name + " effect");
            obj.transform.SetParent(transform, false);
            obj.transform.position = position;
            obj.transform.localScale = new Vector3(width / image.bounds.size.x, height / image.bounds.size.y, 1);
            var sr = obj.AddComponent<SpriteRenderer>();
            sr.sprite = image;
            sr.sortingOrder = order;
            return sr;
        }

        IEnumerator Burn()
        {
            var tree = timber.transform;
            float height = tree.lossyScale.y;
            var foot = tree.position - Vector3.up * (height / 2);
            float delay = Mathf.Max(.1f, timber.breakDelay);

            var fire = new SpriteRenderer[Mathf.CeilToInt(height / .85f)];
            for (int i = 0; i < fire.Length; i++)
            {
                fire[i] = Draw(flame, foot, 1.6f, 2, 6);
                fire[i].flipX = i % 2 == 0;
            }
            bool ash = false;
            for (float t = 0; t < delay + .52f; t += Time.deltaTime)
            {
                if (!ash && t >= delay)
                {
                    ash = true;
                    Scatter(tree, true);
                }
                if (bark) bark.color = Color.Lerp(Color.white, new Color(.19f, .055f, .025f), t / delay);
                for (int i = 0; i < fire.Length; i++)
                {
                    float phase = t - i * delay * .75f / fire.Length;
                    float a = Mathf.Clamp01(phase * 18) * Mathf.Clamp01((delay + .2f - phase) * 4);
                    float h = (1.9f + .43f * Mathf.Sin(phase * 31 + i)) * a;
                    var f = fire[i];
                    f.color = new Color(1, .93f, .82f, a);
                    f.transform.position = foot + new Vector3(.22f * Mathf.Sin(phase * 21 + i * 8),
                        .85f * i + h * .48f + Mathf.Max(0, phase - delay) * 2, 0);
                    f.transform.localScale = new Vector3(1.55f / flame.bounds.size.x, h / flame.bounds.size.y, 1);
                }
                yield return null;
            }
            foreach (var f in fire) Destroy(f.gameObject);
        }

        void Scatter(Transform source, bool ash)
        {
            var random = new System.Random(ash ? 91 : 37);
            float Next() => (float)random.NextDouble();
            float height = source.lossyScale.y;
            int count = Mathf.CeilToInt(height * (ash ? 7 : 4));
            for (int i = 0; i < count; i++)
            {
                var p = source.position + new Vector3((Next() - .5f) * source.lossyScale.x, (Next() - .5f) * height, 0);
                float w = ash ? .03f + Next() * .1f : .15f + Next() * .42f;
                var bit = Draw(shard, p, w, w * (.5f + Next()), 7);
                bit.flipX = i % 2 == 0;
                if (ash) bit.color = i % 3 == 0 ? new Color(1, .41f, .06f) * 2 : new Color(.44f, .31f, .24f);
                var speed = new Vector3((Next() - .5f) * (ash ? 3 : 9), 1 + Next() * 4, 0);
                StartCoroutine(Fly(bit, speed, 650 * (Next() - .5f), .48f + Next() * .45f, ash));
            }
        }

        IEnumerator Fly(SpriteRenderer bit, Vector3 velocity, float spin, float life, bool ash)
        {
            var color = bit.color;
            float floor = ash ? 0 : stone.transform.position.y - stone.transform.lossyScale.y * .5f;
            for (float t = 0; t < life; t += Time.deltaTime)
            {
                float dt = Time.deltaTime;
                velocity.y -= (ash ? 1f : 19f) * dt;
                var pos = bit.transform.position + velocity * dt;
                if (!ash && pos.y < floor)
                {
                    pos.y = floor;
                    velocity.y = Mathf.Abs(velocity.y) * .32f;
                    velocity.x *= .7f;
                }
                bit.transform.position = pos;
                bit.transform.Rotate(0, 0, spin * dt);
                color.a = Mathf.Clamp01((1 - t / life) * 2.2f);
                bit.color = color;
                yield return null;
            }
            Destroy(bit.gameObject);
        }

        IEnumerator Lift()
        {
            var size = Vector3.Scale(door.sprite.bounds.size, door.transform.lossyScale);
            var visual = Draw(door.sprite, door.transform.position, size.x, size.y, 3);
            var start = visual.transform.position;
            for (float t = 0; t < .48f; t += Time.deltaTime)
            {
                visual.transform.position = start + Vector3.up * Mathf.SmoothStep(0, size.y, t / .48f);
                yield return null;
            }
            Destroy(visual.gameObject);
        }
    }
}
