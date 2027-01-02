using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        // ---------- Light feedback shared by every module ----------
        sealed class Effect { public Transform body; public float life, span; public Vector3 speed; public Vector3 size; }
        readonly List<Effect> effects = new();
        AudioSource chimes;
        AudioClip chimeClip;

        void Burst(Vector3 p, Color color, int count = 9)
        {
            if (!world) return;
            var material = LootGlow(color);
            for (int i = 0; i < count; i++)
            {
                var bit = Primitive(PrimitiveType.Sphere, "Faísca", p, Vector3.one * .16f, color, world);
                bit.GetComponent<Renderer>().sharedMaterial = material;
                float angle = i * Mathf.PI * 2 / count;
                effects.Add(new Effect { body = bit.transform, life = .8f, span = .8f, size = bit.transform.localScale,
                    speed = new Vector3(Mathf.Cos(angle) * 2.6f, 2.4f + i % 3, Mathf.Sin(angle) * 2.6f) });
            }
        }

        void Mote(Vector3 p, Color color, float life = 1f, float size = .2f)
        {
            var bit = Primitive(PrimitiveType.Sphere, "Lume breve", p, Vector3.one * size, color, world);
            bit.GetComponent<Renderer>().sharedMaterial = LootGlow(color);
            effects.Add(new Effect { body = bit.transform, life = life, span = life, size = Vector3.one * size, speed = Vector3.up * .35f });
        }

        void UpdateEffects(float dt)
        {
            for (int i = effects.Count - 1; i >= 0; i--)
            {
                var e = effects[i]; e.life -= dt;
                if (e.life <= 0 || !e.body) { if (e.body) Destroy(e.body.gameObject); effects.RemoveAt(i); continue; }
                e.body.position += e.speed * dt; e.speed += Vector3.down * dt * (e.speed.magnitude > 1 ? 5 : 0);
                e.body.localScale = e.size * (e.life / e.span);
            }
        }

        void Chime(int note)
        {
            if (!chimes)
            {
                chimes = gameObject.AddComponent<AudioSource>();
                const int rate = 22050;
                var wave = new float[rate / 2];
                for (int i = 0; i < wave.Length; i++)
                {
                    float t = i / (float)rate;
                    wave[i] = (Mathf.Sin(t * 523.25f * Mathf.PI * 2) + .35f * Mathf.Sin(t * 1569.75f * Mathf.PI * 2)) * Mathf.Exp(-t * 8) * .5f;
                }
                chimeClip = AudioClip.Create("Sino breve", wave.Length, 1, rate, false);
                chimeClip.SetData(wave, 0);
            }
            if (IsSfxMuted()) return;
            float master = MasterSfxScale();
            if (master <= 0.0001f) return;
            int[] scale = { 0, 2, 4, 7, 9, 12, 14, 16 };
            chimes.pitch = Mathf.Pow(2, scale[Mathf.Abs(note) % scale.Length] / 12f);
            chimes.PlayOneShot(chimeClip, .38f * master);
        }

        TextMesh Sign(Transform parent, Vector3 p, string text, Color color, float size = .32f, bool flat = false)
        {
            var sign = new GameObject("Sinal", typeof(TextMesh)).GetComponent<TextMesh>();
            sign.transform.SetParent(parent); sign.transform.position = p;
            sign.transform.rotation = Quaternion.Euler(flat ? 90 : 48, 0, 0);
            sign.characterSize = size; sign.fontSize = 48; sign.text = text; sign.color = color;
            sign.anchor = TextAnchor.MiddleCenter; sign.fontStyle = FontStyle.Bold;
            sign.font = font; sign.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            return sign;
        }

        GameObject Slab(Trigger prop, Color color, float size = 1.9f)
        {
            var slab = Primitive(PrimitiveType.Cylinder, "Laje", prop.position + Vector3.up * .05f, new Vector3(size, .05f, size), color, prop.model.transform);
            return slab;
        }

        void Tint(GameObject part, Color color, bool glow)
        {
            if (part) part.GetComponent<Renderer>().sharedMaterial = glow ? LootGlow(color) : MaterialFor(color);
        }

        // ---------- Module 2: key items and locked doors ----------
        Trigger KeyItem(Mission mission, string tag, string model, Vector3 p, float size, string line, Action taken = null)
        {
            Trigger prop = null;
            prop = Put(mission, tag, model, p, size, "Pegar", () =>
            {
                Retire(prop); Burst(p + Vector3.up * .5f, Ink("FFD98A"), 6); Sfx("ui_coin");
                Say(line, 3); taken?.Invoke();
            });
            return prop;
        }

        // ---------- Module 3: pushable blocks and carts ----------
        sealed class SlidingBlock
        {
            public Trigger prop; public Vector2Int start, cell, plate; public HashSet<Vector2Int> floor = new(), stops = new();
            public List<Vector2Int> solution = new(); public Vector3 motionTo; public bool moving; public int moves;
        }

        static Vector2Int Cardinal(Vector3 v) => Mathf.Abs(v.x) > Mathf.Abs(v.z)
            ? new Vector2Int(v.x > 0 ? 1 : -1, 0) : new Vector2Int(0, v.z > 0 ? 1 : -1);

        Vector2Int Slide(SlidingBlock block, Vector2Int from, Vector2Int direction)
        {
            while (block.floor.Contains(from + direction) && !block.stops.Contains(from + direction) && board.Connected(from, from + direction, null))
                from += direction;
            return from;
        }

        SlidingBlock FindSlidePuzzle(int area)
        {
            var floor = OpenSpots(area, 2.6f).Select(t => t.Key).ToHashSet();
            float Middle(Vector2Int k) => Distance(board.Center(board.Tiles[k]), ZoneCenter(area));
            foreach (var start in floor.OrderBy(Middle))
                foreach (var d1 in Board.Directions)
                {
                    if (!floor.Contains(start - d1)) continue;
                    for (int n1 = 2; n1 <= 3; n1++)
                    {
                        if (!Run(start, d1, n1, out var a)) break;
                        foreach (var d2 in Board.Directions)
                        {
                            if (d2 == d1 || d2 == -d1 || !floor.Contains(a - d2)) continue;
                            for (int n2 = 2; n2 <= 3; n2++)
                            {
                                if (!Run(a, d2, n2, out var b)) break;
                                foreach (var d3 in new[] { d1, -d1 })
                                {
                                    if (!floor.Contains(b - d3) || !Run(b, d3, 2, out var c) && !Run(b, d3, 1, out c)) continue;
                                    var block = new SlidingBlock { start = start, cell = start, plate = c, floor = floor };
                                    block.stops.UnionWith(new[] { a + d1, b + d2, c + d3 });
                                    block.solution.AddRange(new[] { d1, d2, d3 });
                                    if (block.stops.Contains(start - d1) || block.stops.Contains(a - d2) || block.stops.Contains(b - d3)) continue;
                                    if (Slide(block, start, d1) == a && Slide(block, a, d2) == b && Slide(block, b, d3) == c) return block;
                                }
                            }
                        }
                    }
                }
            return null;
            bool Run(Vector2Int from, Vector2Int d, int n, out Vector2Int end)
            {
                end = from;
                for (int i = 0; i < n; i++)
                {
                    if (!floor.Contains(end + d) || !board.Connected(end, end + d, null)) return false;
                    end += d;
                }
                return true;
            }
        }

        // ---------- Module 4: ordered sequences and memory pairs ----------
        sealed class Sequence
        {
            public Mission mission; public Trigger[] keys; public GameObject[] lamps; public Color[] colors; public int[] order;
            public int at, playing = -1, before; public float clock; public bool heard, solved; public Action done;
        }

        readonly Dictionary<Mission, Sequence> missionSequences = new();

        Sequence MakeSequence(Mission mission, Trigger[] keys, GameObject[] lamps, Color[] colors, int[] order, Action done)
        {
            var seq = new Sequence { mission = mission, keys = keys, lamps = lamps, colors = colors, order = order, done = done };
            if (mission != null) missionSequences[mission] = seq;
            return seq;
        }

        void PlaySequence(Sequence s) { s.playing = 0; s.clock = 0; s.at = 0; s.heard = true; }

        void UpdateSequence(Sequence s, float dt)
        {
            if (s.playing < 0) return;
            s.clock -= dt;
            if (s.clock > 0) return;
            if (s.playing > 0) Tint(s.lamps[s.order[s.playing - 1]], s.colors[s.order[s.playing - 1]], false);
            if (s.playing >= s.order.Length) { s.playing = -1; return; }
            int key = s.order[s.playing++];
            Tint(s.lamps[key], s.colors[key], true);
            if (s.mission != null && s.mission.id == "1.4") PlayBellNote(key); else Chime(key);
            Burst(s.keys[key].position + Vector3.up, s.colors[key], 5);
            s.clock = .72f;
        }

        void PressSequence(Sequence s, int key)
        {
            if (s.solved || s.playing >= 0) return;
            if (s.mission != null && s.mission.id == "1.4") PlayBellNote(key); else Chime(key);
            if (s.order[s.at] != key)
            {
                s.at = 0; s.mission.step = s.before;
                for (int i = 0; i < s.lamps.Length; i++) Tint(s.lamps[i], s.colors[i], false);
                Say("A ordem se desfez. Tente de novo.", 3); return;
            }
            Tint(s.lamps[key], s.colors[key], true);
            s.at++;
            if (s.at < s.order.Length) { s.mission.step = Mathf.Min(s.before + s.at, s.mission.goal - 1); return; }
            s.solved = true; s.done();
        }

        int[] Shuffled(int count) => Enumerable.Range(0, count).OrderBy(_ => UnityEngine.Random.value).ToArray();

        // ---------- Module 5: mirrors and carried light ----------
        GameObject Beam(Vector3 from, Vector3 to, Color color) => BuildVolumetricLightBeam(from, to, color);

        Light Lamp(Vector3 p, Color color, float range, float intensity, Transform parent)
        {
            var light = new GameObject("Lume de missão", typeof(Light)).GetComponent<Light>();
            light.transform.SetParent(parent); light.transform.position = p;
            light.type = LightType.Point; light.color = color; light.range = range; light.intensity = intensity;
            light.shadows = LightShadows.None;
            return light;
        }

        // ---------- Module 6: dialogue and d20 ----------
        sealed class Dialog { public string title, text; public (string label, Action act)[] options; }
        sealed class Dice { public int value; public float clock; public string title; public Action<int> done; public Text face; public RectTransform body; public Text note; }
        Dialog dialog;
        Dice dice;
        readonly Queue<int> forcedRolls = new();

        int Roll(int sides) => forcedRolls.Count > 0 ? forcedRolls.Dequeue() : UnityEngine.Random.Range(1, sides + 1);

        void Talk(string title, string text, params (string, Action)[] options)
        {
            if (options.Length == 0) options = new (string, Action)[] { ("Certo", null) };
            dialog = new Dialog { title = title, text = text, options = options };
            StopTouches(); mode = 6;
            ClearUI();
            float width = Mathf.Max(760, options.Length * 300 + 64);
            var body = Panel(width, 330);
            Label(title, body, 32, 20, width - 64, 46, 32, golden, true, true);
            var words = Label(text, body, 40, 74, width - 80, 128, 25, parchment, false, true);
            words.horizontalOverflow = HorizontalWrapMode.Wrap;
            float each = (width - 64 - (options.Length - 1) * 16) / options.Length;
            for (int i = 0; i < options.Length; i++)
            {
                int choice = i;
                UI(options[i].Item1, body, 32 + i * (each + 16), 220, each, 78, () => ChooseDialog(choice), size: 23);
            }
        }

        void ChooseDialog(int choice)
        {
            if (dialog == null || choice < 0 || choice >= dialog.options.Length) return;
            var act = dialog.options[choice].act;
            dialog = null; mode = 1;
            act?.Invoke();
            if (mode == 1) BuildPlayUI();
        }

        void StopTouches()
        {
            touchMove = Vector2.zero; touchAttack = touchSkill = touchDodge = touchSpecial = touchUse = false; touchSwap = touchLifePotion = touchManaPotion = false; moveInput = 0;
        }

        void RollD20(string title, Action<int> done)
        {
            StopTouches(); mode = 6; ClearUI();
            var panel = Panel(560, 440);
            Label(title, panel, 24, 18, 512, 44, 30, golden, true, true);
            var die = R("d20", panel, 180, 76, 200, 200);
            die.pivot = new Vector2(.5f, .5f); die.anchoredPosition = new Vector2(280, -180);
            var art = die.gameObject.AddComponent<RawImage>(); art.texture = D20Texture(); art.raycastTarget = false;
            var face = Label("20", die, 0, 0, 200, 200, 50, Color.white, true, true);
            var note = Label("Rolando...", panel, 24, 292, 512, 38, 24, parchment, true, true);
            dice = new Dice { value = Roll(20), clock = 1.15f, title = title, done = done, face = face, body = die, note = note };
            UI("Continuar", panel, 150, 344, 260, 68, SettleDice, size: 23);
            Sfx("ui_page");
        }

        Texture2D d20Texture;
        Texture2D D20Texture()
        {
            if (d20Texture) return d20Texture;
            const int size = 200;
            d20Texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var hex = new Vector2[6]; var tri = new Vector2[3]; var c = Vector2.one * 100;
            for (int i = 0; i < 6; i++) hex[i] = c + new Vector2(Mathf.Sin(i * Mathf.PI / 3), Mathf.Cos(i * Mathf.PI / 3)) * 94;
            for (int i = 0; i < 3; i++) tri[i] = c + new Vector2(Mathf.Sin(i * Mathf.PI * 2 / 3), Mathf.Cos(i * Mathf.PI * 2 / 3)) * 60;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                var p = new Vector2(x, y);
                if (!Inside(hex, p)) continue;
                float line = float.MaxValue;
                for (int i = 0; i < 6; i++) { line = Mathf.Min(line, Edge(p, hex[i], hex[(i + 1) % 6])); }
                for (int i = 0; i < 3; i++)
                {
                    line = Mathf.Min(line, Edge(p, tri[i], tri[(i + 1) % 3]));
                    for (int j = -1; j <= 1; j++) line = Mathf.Min(line, Edge(p, tri[i], hex[(i * 2 + j + 6) % 6]));
                }
                float shade = Inside(tri, p) ? .78f : .42f + .25f * (y / 200f);
                pixels[y * size + x] = Color.Lerp(new Color(1, .86f, .55f), new Color(.72f * shade, .20f * shade, .30f * shade), Mathf.Clamp01(line - 1.2f));
                pixels[y * size + x].a = 1;
            }
            d20Texture.SetPixels(pixels); d20Texture.Apply();
            return d20Texture;
            static bool Inside(Vector2[] shape, Vector2 p)
            {
                bool sign = false;
                for (int i = 0; i < shape.Length; i++)
                {
                    var a = shape[i]; var b = shape[(i + 1) % shape.Length];
                    bool s = (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x) > 0;
                    if (i == 0) sign = s; else if (s != sign) return false;
                }
                return true;
            }
            static float Edge(Vector2 p, Vector2 a, Vector2 b)
            {
                float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude);
                return Vector2.Distance(p, a + (b - a) * t);
            }
        }

        void SettleDice()
        {
            if (dice == null) return;
            // The first tap shows the result; the second accepts it.
            if (dice.clock > 0) { dice.clock = 0; ShowDice(); return; }
            var roll = dice; dice = null; mode = 1;
            roll.done(roll.value);
            if (mode == 1) BuildPlayUI();
        }

        void ShowDice()
        {
            dice.face.text = dice.value.ToString(); dice.body.localRotation = Quaternion.identity;
            dice.note.text = dice.value == 20 ? "Vinte natural!" : dice.value == 1 ? "Falha crítica" : $"Resultado {dice.value}";
            Chime(dice.value >= 12 ? 5 : 0);
        }

        // ---------- Module 8: one-touch timing bar ----------
        sealed class TimingBar
        {
            public string title; public float at, speed, centre, width; public int hits, need, misses;
            public Action<bool> done; public RectTransform needle, window; public Text note;
        }
        TimingBar bar;

        void StartBar(string title, float speed, float width, int need, Action<bool> done)
        {
            StopTouches(); mode = 6; ClearUI();
            bar = new TimingBar { title = title, speed = speed, width = width, need = need, done = done };
            var panel = Panel(760, 350);
            Label(title, panel, 24, 18, 712, 44, 30, golden, true, true);
            bar.note = Label("Toque quando o marcador entrar no verde", panel, 24, 66, 712, 34, 22, parchment, false, true);
            Fill(panel, 60, 122, 640, 44, new Color(.12f, .09f, .15f, 1));
            bar.window = Fill(panel, 60, 122, 640 * width, 44, new Color(.38f, .78f, .45f, 1)).rectTransform;
            bar.needle = Fill(panel, 60, 114, 12, 60, new Color(1, .87f, .5f, 1)).rectTransform;
            var tap = UI("Puxar!", panel, 190, 200, 380, 112, null, size: 34);
            BindPointer(tap.gameObject, _ => TapBar(), _ => { });
            PlaceBarWindow();
        }

        void PlaceBarWindow()
        {
            bar.centre = Mathf.Lerp(.25f, .8f, UnityEngine.Random.value);
            bar.window.anchoredPosition = new Vector2(60 + 640 * (bar.centre - bar.width * .5f), -122);
        }

        void TapBar()
        {
            if (bar == null) return;
            if (Mathf.Abs(Mathf.PingPong(bar.at, 1) - bar.centre) <= bar.width * .5f)
            {
                bar.hits++; Chime(bar.hits + 1);
                if (bar.hits >= bar.need) { CloseBar(true); return; }
                bar.note.text = $"Acertou {bar.hits}/{bar.need}"; PlaceBarWindow();
            }
            else
            {
                bar.misses++;
                if (bar.misses >= 3) { CloseBar(false); return; }
                bar.note.text = $"Quase. Restam {3 - bar.misses} tentativas";
            }
        }

        void CloseBar(bool success)
        {
            var finished = bar; bar = null; mode = 1;
            finished.done(success);
            if (mode == 1) BuildPlayUI();
        }

        void UpdateMissionPanel(float dt)
        {
            var kb = Keyboard.current;
            bool confirm = kb != null && (kb.eKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame);
            if (bar != null)
            {
                bar.at += dt * bar.speed;
                bar.needle.anchoredPosition = new Vector2(54 + 640 * Mathf.PingPong(bar.at, 1), -114);
                if (confirm) TapBar();
            }
            else if (dice != null)
            {
                if (dice.clock > 0)
                {
                    dice.clock -= dt;
                    dice.body.localRotation = Quaternion.Euler(0, 0, dice.clock * 920);
                    dice.face.text = UnityEngine.Random.Range(1, 21).ToString();
                    if (dice.clock <= 0) ShowDice();
                }
                if (confirm) SettleDice();
            }
            else if (dialog != null && kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame || confirm && dialog.options.Length == 1) ChooseDialog(0);
                else if (kb.digit2Key.wasPressedThisFrame) ChooseDialog(1);
                else if (kb.digit3Key.wasPressedThisFrame) ChooseDialog(2);
            }
        }

        // ---------- Module 9: escorts and guiding animals ----------
        sealed class Guide
        {
            public Trigger prop; public List<Vector3> path; public int leg; public float speed, lead, lost = -1, bob, pause;
            public bool active, ended, defended; public Action arrive, vanish; public Action<int> pass;
        }
        readonly List<Guide> guides = new();

        // lead: advances only while the hero is this close. lost: hides beyond this range.
        Guide Lead(Trigger prop, List<Vector3> path, float speed, float lead, Action arrive, bool defended = false)
        {
            var guide = new Guide { prop = prop, path = path, speed = speed, lead = lead, arrive = arrive, defended = defended };
            guides.Add(guide); return guide;
        }

        void UpdateGuides(float dt)
        {
            for (int i = 0; i < guides.Count; i++)
            {
                var g = guides[i];
                if (!g.prop.model) continue;
                var tr = g.prop.model.transform;
                bool hasAnim = tr.GetComponentInChildren<Animation>() != null;
                if (!g.active || g.ended || !g.prop.owner.Active)
                {
                    if (hasAnim) PlayChar(tr, "Idle_A", .95f);
                    continue;
                }
                if (g.pause > 0)
                {
                    g.pause -= dt;
                    if (hasAnim) PlayChar(tr, "Idle_A", .95f);
                    continue;
                }
                float range = Distance(g.prop.position, hero.position);
                if (g.lost > 0 && range > g.lost)
                {
                    g.active = false;
                    if (hasAnim) PlayChar(tr, "Idle_A", .95f);
                    g.vanish?.Invoke();
                    continue;
                }
                if (range > g.lead || (g.defended && foes.Any(f => f.hp > 0 && Distance(f.body.position, g.prop.position) < 7)))
                {
                    if (hasAnim) PlayChar(tr, "Idle_A", .95f);
                    continue;
                }
                Vector3 startPos = g.prop.position;
                float travel = g.speed * dt;
                while (travel > 0 && g.leg < g.path.Count - 1)
                {
                    Vector3 next = g.path[g.leg + 1], delta = next - g.prop.position;
                    if (delta.magnitude <= travel)
                    {
                        travel -= delta.magnitude; g.prop.position = next; g.leg++; g.pass?.Invoke(g.leg);
                        if (g.pause > 0) break;
                    }
                    else { g.prop.position += delta.normalized * travel; travel = 0; }
                    if (Flat(delta).sqrMagnitude > .01f)
                    {
                        var targetRot = Quaternion.LookRotation(Flat(delta));
                        tr.rotation = hasAnim ? Quaternion.Slerp(tr.rotation, targetRot, Mathf.Clamp01(dt * 10f)) : targetRot;
                    }
                }
                bool moved = (g.prop.position - startPos).sqrMagnitude > 1e-6f;
                if (hasAnim)
                {
                    tr.position = g.prop.position;
                    float walkSpd = g.prop.tag != null && g.prop.tag.StartsWith("escaravelho") ? 1.85f : 1.15f;
                    PlayChar(tr, moved ? "Walking_A" : "Idle_A", moved ? walkSpd : .95f);
                }
                else
                {
                    tr.position = g.prop.position + Vector3.up * Mathf.Abs(Mathf.Sin((time + i) * 7) * g.bob);
                }
                if (g.leg >= g.path.Count - 1)
                {
                    g.ended = true;
                    if (hasAnim) PlayChar(tr, "Idle_A", .95f);
                    g.arrive?.Invoke();
                }
            }
        }

        // ---------- Module 10: secret walls ----------
        // The false wall hides an alcove on the blocked side of an open tile.
        Trigger SecretWall(Mission mission, string tag, Vector3 p, Action opened, bool breakable = true)
        {
            var key = Board.Key(p);
            Vector3 side = Vector3.forward;
            foreach (var d in Board.Directions)
                if (!board.Tiles.TryGetValue(key + d, out var tile) || tile.c == "o") { side = new Vector3(d.x, 0, d.y).normalized; break; }
            float yaw = Mathf.Abs(side.x) > .5f ? 90 : 0;
            string wall = selectedBook switch { 0 or 7 => "dungeon/wall_cracked", 4 => "worlds/ice_spire", 2 => "bits/Stone_Chunks_Large", _ => "dungeon/wall_cracked" };
            var prop = Put(mission, tag, null, p + side * .55f, 1);
            Model(wall, prop.position, prop.model.transform, 1.9f, yaw, maxFootprint: 2.4f);
            PlaceDecal("decal_rachadura_pedra", prop.position - side * .9f + Vector3.up * .04f, 1.5f, 0, new Color(1, 1, 1, .7f), prop.model.transform);
            void Open()
            {
                Retire(prop); Sfx("trap_rocks"); Burst(prop.position + Vector3.up, Ink("D9C6A2"), 12);
                Model("dungeon/chest", p + side * 1.35f, world, .95f, side.x > .5f ? -90 : side.x < -.5f ? 90 : side.z > .5f ? 180 : 0);
                Lamp(p + side * 1.1f + Vector3.up * 1.6f, Ink("FFD27A"), 5, 2.6f, world);
                opened();
            }
            if (breakable) prop.hit = Open;
            secretOpeners[prop] = Open;
            return prop;
        }
        readonly Dictionary<Trigger, Action> secretOpeners = new();

        // Small animals use Hi3D fauna when available, falling back to simple toy shapes.
        GameObject Animal(Trigger prop, string kind, float scale = 1)
        {
            var root = prop.model.transform; Vector3 o = prop.position;
            string hi3dFauna = kind switch
            {
                "besouro" => Swap("fauna_escaravelho", null),
                "libelula" => Swap("fauna_libelula", null),
                "peixe" => Swap("fauna_peixe_lama", null),
                _ => null
            };
            if (hi3dFauna != null)
            {
                float h = kind == "besouro" ? 0.68f : kind == "libelula" ? 0.62f : 0.68f;
                Vector3 at = kind == "libelula" ? o + Vector3.up * 1.15f : o;
                var m = Model(hi3dFauna, at, root, h * scale, 0f, maxFootprint: 1.1f * scale);
                if (kind == "besouro" && m)
                {
                    PrepareEmbeddedAnimation(m);
                    var flame = Primitive(PrimitiveType.Sphere, "Lume", o + Vector3.up * (0.68f * scale), Vector3.one * (0.12f * scale), Ink("FFC25A"), root);
                    flame.GetComponent<Renderer>().sharedMaterial = FlameMaterial();
                }
                return m ?? prop.model;
            }
            GameObject Part(PrimitiveType type, float x, float y, float z, float w, float h, float d, string color, bool glow = false)
            {
                var part = Primitive(type, kind, o + new Vector3(x, y, z) * scale, new Vector3(w, h, d) * scale, Ink(color), root);
                if (glow) part.GetComponent<Renderer>().sharedMaterial = LootGlow(Ink(color));
                return part;
            }
            const PrimitiveType S = PrimitiveType.Sphere, C = PrimitiveType.Cube;
            switch (kind)
            {
                case "besouro": case "rola-ouro":
                    string shell = kind == "besouro" ? "4B3A5E" : "D9A53A";
                    Part(S, 0, .22f, 0, .5f, .34f, .66f, shell); Part(S, 0, .2f, .36f, .28f, .22f, .24f, "2E2436");
                    for (int i = -1; i <= 1; i++) { Part(C, .28f, .1f, i * .2f, .3f, .05f, .05f, "2E2436"); Part(C, -.28f, .1f, i * .2f, .3f, .05f, .05f, "2E2436"); }
                    if (kind == "besouro") { Part(PrimitiveType.Cylinder, 0, .5f, -.05f, .12f, .14f, .12f, "F3E6C8"); Part(S, 0, .7f, -.05f, .13f, .2f, .13f, "FFC25A", true); }
                    else Part(S, 0, .32f, .72f, .6f, .6f, .6f, "F2C14E", true);
                    break;
                case "libelula": case "mariposa":
                    string body = kind == "libelula" ? "5FE0C8" : "D9B7FF";
                    Part(S, 0, 1.3f, 0, .12f, .12f, .52f, body, true);
                    Part(C, .24f, 1.36f, .05f, .42f, .02f, .17f, "DDF5F0"); Part(C, -.24f, 1.36f, .05f, .42f, .02f, .17f, "DDF5F0");
                    break;
                case "canario": case "corvo": case "coruja": case "origami":
                    string feather = kind switch { "canario" => "F6D64A", "corvo" => "2B2A38", "origami" => "F2EBDC", _ => "C9B08E" };
                    float big = kind == "canario" ? .75f : 1.15f;
                    if (kind == "origami")
                    {
                        Part(C, 0, .34f, 0, .36f, .46f, .3f, feather).transform.rotation = Quaternion.Euler(0, 45, 0);
                        Part(C, 0, .66f, 0, .32f, .28f, .28f, "E3D6BC").transform.rotation = Quaternion.Euler(0, 0, 45);
                    }
                    else { Part(S, 0, .34f * big, 0, .42f * big, .56f * big, .42f * big, feather); Part(S, 0, .70f * big, .06f, .34f * big, .32f * big, .34f * big, feather); }
                    Part(C, .24f * big, .36f * big, -.04f, .07f, .4f * big, .3f * big, kind == "corvo" ? "1D1C28" : feather);
                    Part(C, -.24f * big, .36f * big, -.04f, .07f, .4f * big, .3f * big, kind == "corvo" ? "1D1C28" : feather);
                    Part(C, 0, .66f * big, .26f * big, .08f, .07f, .16f, "E8A13B");
                    Part(S, .09f * big, .75f * big, .2f * big, .09f, .1f, .06f, "FFF2B0", true); Part(S, -.09f * big, .75f * big, .2f * big, .09f, .1f, .06f, "FFF2B0", true);
                    break;
                case "lesma":
                    Part(S, 0, .16f, 0, .34f, .26f, .9f, "8FD6E8"); Part(S, 0, .38f, -.1f, .44f, .44f, .44f, "B48CF2", true);
                    Part(C, .08f, .42f, .4f, .04f, .26f, .04f, "8FD6E8"); Part(C, -.08f, .42f, .4f, .04f, .26f, .04f, "8FD6E8");
                    break;
                case "calango": case "lagartixa":
                    string skin = kind == "calango" ? "C9A25C" : "FF7A3C";
                    Part(S, 0, .15f, 0, .26f, .2f, .62f, skin, kind != "calango"); Part(S, 0, .19f, .38f, .24f, .18f, .28f, skin); Part(C, 0, .11f, -.5f, .09f, .08f, .58f, skin);
                    for (int i = -1; i <= 1; i += 2) { Part(C, i * .19f, .07f, .16f, .2f, .06f, .07f, skin); Part(C, i * .19f, .07f, -.16f, .2f, .06f, .07f, skin); }
                    break;
                case "lebre":
                    Part(S, 0, .28f, 0, .42f, .44f, .58f, "FBFBFF"); Part(S, 0, .55f, .26f, .32f, .3f, .32f, "FBFBFF"); Part(S, 0, .3f, -.32f, .2f, .2f, .2f, "D8ECFF");
                    Part(S, .09f, .86f, .2f, .1f, .42f, .08f, "F6DFE6"); Part(S, -.09f, .86f, .2f, .1f, .42f, .08f, "F6DFE6");
                    break;
                case "tatu":
                    Part(S, 0, .34f, 0, .66f, .6f, .82f, "6B5F63");
                    for (int i = -1; i <= 1; i++) Part(S, 0, .37f, i * .2f, .7f, .62f, .1f, "B0623A", true);
                    Part(S, 0, .24f, .48f, .24f, .24f, .32f, "8B7B7E");
                    break;
                case "pena":
                    Part(C, 0, .95f, 0, .05f, .9f, .05f, "E9D5A4").transform.rotation = Quaternion.Euler(0, 0, 18);
                    Part(S, -.17f, 1.25f, 0, .24f, .8f, .06f, "8FB9F2", true).transform.rotation = Quaternion.Euler(0, 0, 18);
                    break;
                case "peixe":
                    Part(S, 0, .3f, 0, .22f, .34f, .66f, "8D7A4E"); Part(C, 0, .3f, -.4f, .05f, .36f, .22f, "B59A5E");
                    break;
            }
            return root.gameObject;
        }

        void Reveal(Trigger prop) { prop.live = true; prop.model.SetActive(true); }
        void Conceal(Trigger prop) { prop.live = false; prop.model.SetActive(false); }

        void KeyShape(Trigger prop, Color color)
        {
            var root = prop.model.transform; Vector3 p = prop.position + Vector3.up * .75f;
            foreach (var part in new[] { Primitive(PrimitiveType.Sphere, "Argola", p + Vector3.left * .3f, new Vector3(.36f, .36f, .12f), color, root),
                Primitive(PrimitiveType.Cube, "Haste", p + Vector3.right * .12f, new Vector3(.6f, .1f, .1f), color, root),
                Primitive(PrimitiveType.Cube, "Dente", p + new Vector3(.34f, -.12f, 0), new Vector3(.1f, .2f, .1f), color, root) })
                part.GetComponent<Renderer>().sharedMaterial = LootGlow(color);
        }

        void Reskin(Opponent foe, string model, float size)
        {
            foreach (var part in foe.body.GetComponentsInChildren<Renderer>()) part.enabled = false;
            foe.skin = model; foe.skinSize = size;
            var skin = Model(model, foe.body.position, foe.body, size, 180);
            if (!skin) return;
            foe.model = skin.transform; foe.rigged = false; foe.limbs = null;
        }

        // A block that advances one tile per push along a straight or bent rail.
        void PushRail(Mission mission, Trigger prop, List<Vector3> path, Action arrived)
        {
            int at = 0; bool moving = false;
            prop.use = () =>
            {
                if (moving || at >= path.Count - 1) return;
                at++; moving = true; Sfx("scene_lever");
            };
            mission.tick += dt =>
            {
                if (!moving) return;
                MoveProp(prop, Vector3.MoveTowards(prop.position, path[at], dt * 6));
                if ((prop.position - path[at]).sqrMagnitude > .001f) return;
                moving = false;
                if (at < path.Count - 1) return;
                Retire(prop, false); arrived();
            };
        }

        // A guide starts when the hero comes close and returns home when it loses them.
        void WakeGuide(Mission mission, Guide guide, float range)
        {
            var home = guide.path[0];
            guide.vanish ??= () => { guide.leg = 0; MoveProp(guide.prop, home); };
            mission.tick += _ =>
            {
                if (!guide.active && !guide.ended && Distance(guide.prop.position, hero.position) < range) guide.active = true;
            };
        }

        void MoveProp(Trigger prop, Vector3 p) { prop.position = p; prop.model.transform.position = p; }
    }
}
