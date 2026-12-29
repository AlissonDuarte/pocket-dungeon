using System;
using System.Collections.Generic;
using UnityEngine;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        static Dictionary<string, AnimationClip> sharedAnimClips;

        static void EnsureAnimLibrary()
        {
            if (sharedAnimClips != null && sharedAnimClips.Count > 0) return;
            sharedAnimClips = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            string[] sources =
            {
                "Pocket/Models/skeletons/Rig_Medium_General",
                "Pocket/Models/skeletons/Rig_Medium_MovementBasic",
                "Pocket/Models/models/guardian"
            };
            foreach (string path in sources)
            {
                var clips = Resources.LoadAll<AnimationClip>(path);
                if (clips == null) continue;
                foreach (var clip in clips)
                {
                    if (!clip || clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase)) continue;
                    string key = NormalizeClipName(clip.name);
                    if (!sharedAnimClips.ContainsKey(key))
                    {
                        clip.legacy = true;
                        clip.wrapMode = ClipWrapMode(key);
                        sharedAnimClips[key] = clip;
                    }
                }
            }
        }

        static string NormalizeClipName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            int pipe = raw.LastIndexOf('|');
            return pipe >= 0 ? raw.Substring(pipe + 1) : raw;
        }

        static WrapMode ClipWrapMode(string key)
        {
            if (key.StartsWith("Idle", StringComparison.OrdinalIgnoreCase) ||
                key.StartsWith("Walk", StringComparison.OrdinalIgnoreCase) ||
                key.StartsWith("Walking", StringComparison.OrdinalIgnoreCase) ||
                key.StartsWith("Running", StringComparison.OrdinalIgnoreCase) ||
                key.StartsWith("Block", StringComparison.OrdinalIgnoreCase) ||
                key.StartsWith("Charge", StringComparison.OrdinalIgnoreCase))
                return WrapMode.Loop;
            if (key.StartsWith("Death", StringComparison.OrdinalIgnoreCase))
                return WrapMode.ClampForever;
            return WrapMode.ClampForever;
        }

        // v19: 7 custom-rigged creatures with embedded organic FBX clips (must NOT receive Rig_Medium clips).
        static readonly HashSet<string> CustomRigHi3D = new(StringComparer.OrdinalIgnoreCase)
        {
            "bruxa_lodo", "sapo_rei", "sapo", "mutuca", "lodao", "lodo", "npc_aprendiz"
        };
        static readonly Dictionary<string, Dictionary<string, AnimationClip>> customAnimClips = new(StringComparer.OrdinalIgnoreCase);

        static string FindCustomHi3DId(GameObject root)
        {
            if (!root) return null;
            string n = root.name.Replace("(Clone)", "").Trim();
            if (CustomRigHi3D.Contains(n)) return n;
            foreach (Transform ch in root.transform)
            {
                string cn = ch.name.Replace("(Clone)", "").Trim();
                if (CustomRigHi3D.Contains(cn)) return cn;
            }
            return null;
        }

        static Dictionary<string, AnimationClip> LoadCustomClips(string id)
        {
            if (customAnimClips.TryGetValue(id, out var map)) return map;
            map = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            var clips = Resources.LoadAll<AnimationClip>("Pocket/Models/hi3d/" + id);
            if (clips != null)
            {
                foreach (var clip in clips)
                {
                    if (!clip || clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase)) continue;
                    string key = NormalizeClipName(clip.name);
                    if (!map.ContainsKey(key))
                    {
                        clip.legacy = true;
                        clip.wrapMode = ClipWrapMode(key);
                        map[key] = clip;
                    }
                }
            }
            return customAnimClips[id] = map;
        }

        // One entry per animated character, so gameplay never searches the hierarchy each frame.
        sealed class CharRig
        {
            public Animation anim;
            public string now;
            public readonly Dictionary<string, string> keys = new();
        }
        static readonly Dictionary<Transform, CharRig> rigs = new();

        static Animation SetupCharacterAnim(GameObject root, bool alwaysAnimate = false)
        {
            if (!root) return null;
            bool hasSkinned = root.GetComponentInChildren<SkinnedMeshRenderer>() != null;
            if (!hasSkinned) return null;
            var anim = root.GetComponentInChildren<Animation>();
            string customId = FindCustomHi3DId(root);
            if (customId != null)
            {
                if (!anim) anim = root.AddComponent<Animation>();
                anim.playAutomatically = false;
                anim.cullingType = alwaysAnimate ? AnimationCullingType.AlwaysAnimate : AnimationCullingType.BasedOnRenderers;
                var customMap = LoadCustomClips(customId);
                foreach (var kv in customMap)
                    if (anim.GetClip(kv.Key) == null) anim.AddClip(kv.Value, kv.Key);
                return anim;
            }
            EnsureAnimLibrary();
            if (!anim) anim = root.AddComponent<Animation>();
            anim.playAutomatically = false;
            anim.cullingType = alwaysAnimate ? AnimationCullingType.AlwaysAnimate : AnimationCullingType.BasedOnRenderers;
            foreach (var kv in sharedAnimClips)
                if (anim.GetClip(kv.Key) == null) anim.AddClip(kv.Value, kv.Key);
            return anim;
        }

        static string ResolveClip(Animation anim, string name)
        {
            if (!anim || string.IsNullOrEmpty(name)) return null;
            if (anim.GetClip(name) != null) return name;
            foreach (AnimationState st in anim)
                if (st.name.StartsWith(name, StringComparison.OrdinalIgnoreCase)) return st.name;
            // Fallback from Rig_Medium names to custom embedded clip names (Idle, Walk, Attack, Death)
            string fallback = name switch
            {
                "Idle_A" => "Idle",
                "Walking_A" or "Running_A" => "Walk",
                "Attack_A" or "Attack_B" or "Attack_C" or "Use_Item" or "Throw" => "Attack",
                "Death_A" => "Death",
                _ => null
            };
            if (fallback != null && anim.GetClip(fallback) != null) return fallback;
            return null;
        }

        static CharRig RigOf(Transform root)
        {
            if (!root) return null;
            if (!rigs.TryGetValue(root, out var rig) || !rig.anim)
                rigs[root] = rig = new CharRig { anim = root.GetComponentInChildren<Animation>(true) };
            return rig.anim ? rig : null;
        }

        // Same rules as util.play in the original: .12 s blend, and the same clip is left alone unless restarted.
        static void PlayChar(Transform root, string name, float speed = 1f, bool restart = false, float fade = .12f)
        {
            var rig = RigOf(root);
            if (rig == null) return;
            if (!rig.keys.TryGetValue(name, out var key)) rig.keys[name] = key = ResolveClip(rig.anim, name);
            if (key == null) return;
            var st = rig.anim[key];
            if (st == null) return;
            st.speed = speed;
            if (!restart && rig.now == key && rig.anim.IsPlaying(key)) return;
            st.wrapMode = ClipWrapMode(key);
            if (restart) { st.time = 0; fade = Mathf.Min(fade, .07f); }
            if (rig.now == null || rig.now == key && restart) rig.anim.Play(key, PlayMode.StopAll);
            else rig.anim.CrossFade(key, fade, PlayMode.StopAll);
            rig.now = key;
        }

        static float ClipLength(Transform root, string name)
        {
            var rig = RigOf(root);
            string key = rig == null ? null : ResolveClip(rig.anim, name);
            return key == null ? 0 : rig.anim[key].length;
        }

        void PlayHero(string name, float speed = 1f, bool restart = false) => PlayChar(costume, name, speed, restart);

        // ---------- Per-frame presentation ----------
        sealed class Corpse { public Transform body; public float age, life; public bool rigged, major; public Vector3 size; }
        sealed class Slash { public GameObject body; public Mesh mesh; public Material material; public Color color; public float age; }
        sealed class Popup { public TextMesh text, shade; public float age, size; public Vector3 from, drift; }
        sealed class Flash { public Renderer[] parts; public float left; }
        readonly List<Corpse> corpses = new();
        readonly List<Slash> slashes = new();
        readonly List<Popup> popups = new();
        readonly List<Flash> flashes = new();
        static MaterialPropertyBlock tintBlock;
        float hitStop, shake, dying;
        int popupSeq;

        void ResetPresentation()
        {
            foreach (var s in slashes) { Destroy(s.mesh); Destroy(s.material); }
            corpses.Clear(); slashes.Clear(); popups.Clear(); flashes.Clear(); rigs.Clear();
            hitStop = shake = dying = 0; popupSeq = 0;
        }

        void AnimatePresentation(float dt)
        {
            for (int i = flashes.Count - 1; i >= 0; i--)
            {
                var f = flashes[i]; f.left -= dt;
                if (f.left > 0) continue;
                foreach (var r in f.parts) if (r) r.SetPropertyBlock(null);
                flashes.RemoveAt(i);
            }
            for (int i = corpses.Count - 1; i >= 0; i--)
            {
                var c = corpses[i]; c.age += dt;
                if (!c.body) { corpses.RemoveAt(i); continue; }
                float total = c.life > 0f ? c.life : (c.rigged ? 1.6f : 0.55f);
                if (c.rigged)
                {
                    float sinkStart = c.major ? 1.45f : 1.05f;
                    if (c.age > sinkStart) c.body.position += Vector3.down * (dt * (c.major ? 1.8f : 2.4f));
                }
                else
                {
                    float t = Mathf.Clamp01(c.age / total);
                    c.body.Rotate(dt * 210f, dt * 130f, dt * 180f, Space.Self);
                    c.body.position += Vector3.up * (Mathf.Sin(t * Mathf.PI) * dt * 1.1f);
                    float shrink = t < 0.45f ? 1f : Mathf.Lerp(1f, 0.05f, (t - 0.45f) / 0.55f);
                    c.body.localScale = c.size * shrink;
                }
                if (c.age < total) continue;
                rigs.Remove(c.body); Destroy(c.body.gameObject); corpses.RemoveAt(i);
            }
            for (int i = slashes.Count - 1; i >= 0; i--)
            {
                var s = slashes[i]; s.age += dt;
                float t = s.age / .2f;
                if (t < 1 && s.body)
                {
                    var c = s.color; c.a *= 1 - t; s.material.SetColor("_BaseColor", c);
                    s.body.transform.localScale = Vector3.one * Mathf.Lerp(.92f, 1.1f, t);
                    continue;
                }
                Destroy(s.body); Destroy(s.mesh); Destroy(s.material); slashes.RemoveAt(i);
            }
            for (int i = popups.Count - 1; i >= 0; i--)
            {
                var p = popups[i]; p.age += dt;
                if (!p.text) { popups.RemoveAt(i); continue; }
                float t = p.age / .68f;
                FitPopup(p);
                float a = Mathf.Clamp01((1 - t) * 2.5f);
                var ink = p.text.color; ink.a = a; p.text.color = ink;
                p.shade.color = new Color(.10f, .06f, .12f, a * .88f);
                if (t >= 1) { Destroy(p.text.gameObject); popups.RemoveAt(i); }
            }
        }

        void RefreshPopups()
        {
            for (int i = 0; i < popups.Count; i++) FitPopup(popups[i]);
        }

        void FitPopup(Popup p)
        {
            if (!p.text || !view) return;
            float t = Mathf.Clamp01(p.age / .68f);
            float punch = 1f + .24f * Mathf.Clamp01(1f - p.age / .11f);
            Vector3 pos = p.from + p.drift * (1f - (1f - t) * (1f - t));
            float dist = Mathf.Max(1.2f, Vector3.Dot(pos - view.transform.position, view.transform.forward));
            float frustumH = view.orthographic
                ? view.orthographicSize * 2f
                : 2f * dist * Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad);
            // TextMesh (fontSize 48) mede ~4.8 * characterSize em unidades do mundo na escala 1.
            // Limita a altura aparente na tela (~2.2% a 3.6% da tela) mesmo com câmera próxima.
            float rawH = 4.8f * p.size * punch;
            float maxScreenFrac = Mathf.Clamp(p.size * .27f, .026f, .042f);
            float maxH = frustumH * maxScreenFrac;
            float scale = rawH > maxH ? punch * (maxH / Mathf.Max(.001f, rawH)) : punch;
            p.text.transform.localScale = Vector3.one * scale;
            p.text.transform.SetPositionAndRotation(pos, view.transform.rotation);
        }

        void FlashModel(Transform model, Color tint, float seconds)
        {
            if (!model) return;
            tintBlock ??= new MaterialPropertyBlock();
            tintBlock.SetColor("_BaseColor", tint);
            var parts = model.GetComponentsInChildren<Renderer>();
            foreach (var r in parts) r.SetPropertyBlock(tintBlock);
            flashes.Add(new Flash { parts = parts, left = seconds });
        }

        void PopNumber(Vector3 p, float amount, Color color, float size, string mark = "")
        {
            if (!world || amount < .5f || popups.Count > 24) return;
            string value = Mathf.CeilToInt(amount) + mark;
            float side = ((popupSeq++ % 3) - 1) * .28f;
            Vector3 origin = p + (view ? view.transform.right * side : Vector3.right * side);
            var text = Sign(world, origin, value, color, size);
            var shade = Sign(text.transform, origin, value, Color.black, size);
            float off = Mathf.Max(.022f, size * .26f);
            shade.transform.localPosition = new Vector3(off, -off, .02f);
            shade.transform.localRotation = Quaternion.identity;
            text.GetComponent<MeshRenderer>().sortingOrder = 2;
            shade.GetComponent<MeshRenderer>().sortingOrder = 1;
            var popup = new Popup
            {
                text = text, shade = shade, from = origin, size = size,
                drift = (view ? view.transform.right * (side * .45f) : Vector3.zero) + Vector3.up * .82f
            };
            popups.Add(popup);
            FitPopup(popup);
        }

        void Fell(Opponent foe)
        {
            if (!foe.model || !world) return;
            foe.model.SetParent(world, true);
            bool major = foe.boss || IsMiniBoss(foe);
            if (foe.rigged) { rigs.Remove(foe.model); PlayChar(foe.model, "Death_A", major ? 0.95f : 1.3f, true); }
            else Burst(foe.model.position + Vector3.up * .7f, Ink(book.theme == "pantano" ? "B46BE0" : "8D7A82"), major ? 24 : 14);
            corpses.Add(new Corpse { body = foe.model, rigged = foe.rigged, major = major, life = foe.rigged ? (major ? 2.1f : 1.6f) : (major ? 0.85f : 0.55f), size = foe.model.localScale });
        }

        // ---------- Opponents ----------
        void AnimateFoes(float dt)
        {
            if (dt <= 0) return;
            foreach (var e in foes)
            {
                if (e.hp <= 0 || !e.body) continue;
                var at = e.body.position;
                float pace = Flat(at - e.lastPos).magnitude / dt;
                e.lastPos = at;
                e.pace = Mathf.Lerp(e.pace, Mathf.Min(pace, 9), 1 - Mathf.Exp(-14 * dt));
                e.clock += dt; e.flinch -= dt; e.swing -= dt;
                if (e.stun <= 0 && e.jumpTime <= 0 && (e.windup > 0 || e.pace < .3f) && hero)
                {
                    Vector3 look = Flat((e.windup > 0 ? e.aim : hero.position) - at);
                    if (look.sqrMagnitude > .04f)
                        e.body.rotation = Quaternion.Slerp(e.body.rotation, Quaternion.LookRotation(look), 1 - Mathf.Exp(-10 * dt));
                }
                if (!e.rigged) { AnimateBeast(e); continue; }
                if (e.emerge > 0 || e.flinch > 0 || e.windup > 0 || e.swing > 0) continue;
                if (e.stun <= 0 && e.pace > .3f) PlayChar(e.model, e.pace > 4.4f ? "Running_A" : "Walking_A", 1.3f);
                else PlayChar(e.model, "Idle_A");
            }
        }

        // The clip starts with the wind-up and lands together with the blow.
        void StartWindup(Opponent e)
        {
            TryPlayEnemyAudioHook(e, EnemyAudioEvent.Windup);
            VfxEnemyCharge(e);
            if (!e.rigged) return;
            string kind = e.data.attack;
            float total = e.windup + (kind == "shoot" || kind == "lob" ? .5f : .27f);
            e.flinch = 0; e.swing = total + .3f;
            if (e.boss) PlayChar(e.model, "Attack_C", .5f / total, true);
            else if (kind == "slam") PlayChar(e.model, "Attack_C", .5f / total, true);
            else if (kind == "shoot") PlayChar(e.model, "Use_Item", 1, true);
            else if (kind == "lob") PlayChar(e.model, "Throw", 1.1f, true);
            else PlayChar(e.model, "Attack_A", .23f / total, true);
        }

        void AnimateBeast(Opponent e)
        {
            var m = e.model;
            if (!m) return;
            if (e.limbs == null)
            {
                e.limbs = new Dictionary<string, (Transform, Quaternion)>();
                var back = Quaternion.Inverse(e.body.rotation);
                foreach (var part in m.GetComponentsInChildren<Transform>())
                    if (part != m) e.limbs[part.name] = (part, back * part.rotation);
                e.restPos = m.localPosition; e.restTurn = m.localRotation; e.restSize = m.localScale;
            }
            float t = e.clock, pace = Mathf.Clamp01(e.pace / 2);
            bool ready = e.windup > 0, strike = e.jumpTime > 0;
            float lift = 0, pitch = 0; Vector3 stretch = Vector3.one;
            string id = e.data.model;
            if (id.Contains("/bat"))
            {
                lift = Mathf.Sin(5 * t) * .12f - (strike ? .5f : 0);
                Limb("WingL", 0, 0, -Mathf.Sin(17 * t) * 40); Limb("WingR", 0, 0, Mathf.Sin(17 * t) * 40);
            }
            else if (id.Contains("/frog"))
            {
                stretch = ready ? new Vector3(1, .8f, 1) : Vector3.one;
                lift = Mathf.Abs(Mathf.Sin(7 * t)) * .3f * pace;
                float kick = strike ? 52 : 0; Limb("LegL", kick, 0, 0); Limb("LegR", kick, 0, 0);
            }
            else if (id.Contains("/slime"))
            {
                float q = Mathf.Sin(6 * t) * .1f + (ready ? .25f : 0);
                stretch = new Vector3(1 + q, 1 - q, 1 + q);
            }
            else
            {
                bool flying = id.Contains("ghost") || id.Contains("imp") || id.Contains("bookling");
                lift = flying ? .25f + Mathf.Sin(4 * t) * .12f : Mathf.Abs(Mathf.Sin(12 * t)) * .08f * pace;
                pitch = ready ? -17 : 0;
                for (int i = 0; i < 4; i++) Limb("Leg" + i, Mathf.Sin(13 * t + (i is 1 or 2 ? Mathf.PI : 0)) * 34 * pace, 0, 0);
                Limb("Tail", 0, Mathf.Sin(7 * t) * 17, 0);
                Limb("WingL", 0, Mathf.Sin(15 * t) * 29, 0); Limb("WingR", 0, -Mathf.Sin(15 * t) * 29, 0);
                Limb("Jaw", ready ? -29 : -Mathf.Abs(Mathf.Sin(5 * t)) * 14, 0, 0);
            }
            // Meshes were authored Z-up, so the vertical axis of the squash is local Z.
            bool zUp = Mathf.Abs(Vector3.Dot(e.restTurn * Vector3.forward, Vector3.up)) > .7f;
            m.localScale = Vector3.Scale(e.restSize, zUp ? new Vector3(stretch.x, stretch.z, stretch.y) : stretch);
            m.localPosition = e.restPos + Vector3.up * lift;
            m.localRotation = Quaternion.Euler(pitch, 0, 0) * e.restTurn;

            void Limb(string name, float x, float y, float z)
            {
                if (e.limbs.TryGetValue(name, out var limb) && limb.Item1)
                    limb.Item1.rotation = e.body.rotation * Quaternion.Euler(pitch, 0, 0) * Quaternion.Euler(x, y, z) * limb.Item2;
            }
        }

        // Talkative residents breathe; the sleeping giant and the frozen statue stay still.
        void WakeResidents()
        {
            residents.Clear();
            foreach (var item in items)
                if (item.kind == "guia" && item.model) Greet(item.model.transform);
            foreach (var prop in missionProps)
            {
                if (prop.model && prop.prompt == Talkative && prop.model.transform.childCount > 0 &&
                    prop.model.transform.GetChild(0).name is "guardian" or "ghost" or "goblin" or "automaton" or "bookling" or "Rogue" or "Mage" or "npc_escudeiro" or "npc_herborista" or "npc_aprendiz" or "coveiro")
                    Greet(prop.model.transform);
                if (!prop.model || prop.tag is "gigante" or "estátua") continue;
                var skin = prop.model.GetComponentInChildren<SkinnedMeshRenderer>();
                if (!skin || !SetupCharacterAnim(prop.model)) continue;
                if (FindCustomHi3DId(prop.model) == null)
                    prop.model.transform.localScale *= 1.32f; // residents stand next to a 2.3 m traveller
                PlayChar(prop.model.transform, "Idle_A", .92f + (Mathf.Abs(prop.tag.GetHashCode()) % 9) * .02f);
            }
            WakeLivingNpcs();
        }

        // People look at the traveller who comes close to talk.
        readonly List<(Transform body, Vector3 last)> residents = new();
        void Greet(Transform body)
        {
            body.rotation = Quaternion.Euler(0, 180, 0);
            residents.Add((body, body.position));
        }
        void TurnResidents(float dt)
        {
            for (int i = 0; i < residents.Count; i++)
            {
                var (body, last) = residents[i];
                if (!body) continue;
                var at = body.position; residents[i] = (body, at);
                Vector3 to = Flat(hero.position - at);
                if (at != last || to.sqrMagnitude > 49 || to.sqrMagnitude < .1f) continue;
                body.rotation = Quaternion.Slerp(body.rotation, Quaternion.LookRotation(to), 1 - Mathf.Exp(-6 * dt));
            }
            UpdateLivingNpcs(dt);
        }

        // Crescent that follows the blade and fades in .2 s (v16: UV-mapped gradient slash + additive spark trail)
        void SpawnSwoosh(Vector3 pos, Vector3 dir, float radius, float arcDeg, Color color)
        {
            if (!world) return;
            var go = new GameObject("Corte", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(world, false);
            go.transform.position = pos + Vector3.up * 1.02f;
            go.transform.rotation = Quaternion.LookRotation(dir.sqrMagnitude > .001f ? dir : Vector3.forward);
            int segs = Mathf.Max(12, Mathf.RoundToInt(arcDeg / 5f));
            var verts = new Vector3[(segs + 1) * 2];
            var uvs = new Vector2[(segs + 1) * 2];
            var tris = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs, a = (t - .5f) * arcDeg * Mathf.Deg2Rad;
                var ray = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                float inner = Mathf.Lerp(radius * .92f, radius * .24f, Mathf.Sin(t * Mathf.PI));
                verts[i * 2] = ray * inner; verts[i * 2 + 1] = ray * (radius * 1.12f);
                uvs[i * 2] = new Vector2(t, 0f); uvs[i * 2 + 1] = new Vector2(t, 1f);
                if (i == segs) continue;
                int k = i * 6, v = i * 2;
                tris[k] = v; tris[k + 1] = v + 1; tris[k + 2] = v + 3; tris[k + 3] = v; tris[k + 4] = v + 3; tris[k + 5] = v + 2;
            }
            var mesh = new Mesh { vertices = verts, uv = uvs, triangles = tris };
            mesh.RecalculateNormals();
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var mat = new Material(PocketFx.Mat(true, PocketVfxTex.SlashArc(), "slash_arc"));
            bool heavy = arcDeg >= 160f;
            Color hdr = heavy ? new Color(1.5f, 1.25f, .62f, .95f) : new Color(1.25f, 1.38f, 1.6f, .9f);
            mat.SetColor("_BaseColor", hdr);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            slashes.Add(new Slash { body = go, mesh = mesh, material = mat, color = hdr });
            VfxSlashTrail(pos, dir, radius, arcDeg, heavy);
        }
    }
}