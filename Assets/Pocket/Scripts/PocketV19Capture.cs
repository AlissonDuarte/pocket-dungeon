using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    // v19: captures and automated verification for the 7 Blender-rigged organic FBX creatures
    // (bruxa_lodo, sapo_rei, sapo, mutuca, lodao, lodo in Swamp + npc_aprendiz in Crypt).
    public sealed partial class PocketGame
    {
        IEnumerator V19Film(string folder)
        {
            // ---------- 1. SWAMP: all 6 animated Swamp creatures in scene (Idle -> Walk -> Attack -> Death) ----------
            OpenBook(1);
            for (int a = 0; a < book.areas.Length; a++) cleared.Add(a);
            touchMove = Vector2.zero;
            foreach (var old in foes) if (old.body) Destroy(old.body.gameObject);
            foes.Clear();

            Vector3 sSpot = ZoneCenter(0);
            Spawn("sapo_rei", sSpot + new Vector3(-2.6f, 0f, 1.8f), boss: true);
            Spawn("lodao", sSpot + new Vector3(-0.3f, 0f, 2.0f));
            Spawn("*bruxa", sSpot + new Vector3(2.2f, 0f, 1.8f));
            Spawn("sapo", sSpot + new Vector3(-2.1f, 0f, -0.3f));
            Spawn("lodo", sSpot + new Vector3(-0.2f, 0f, -0.3f));
            Spawn("morcego", sSpot + new Vector3(1.8f, 0f, -0.2f)); // mutuca in Swamp

            foreach (var f in foes)
            {
                f.stun = 99f;
                f.body.rotation = Quaternion.LookRotation(Vector3.back);
            }

            hero.position = Move(sSpot, new Vector3(0f, 0f, -3.0f));
            forward = Vector3.forward;
            hero.rotation = Quaternion.LookRotation(forward);
            CameraFollow(true);

            // Capture animation frames for GIF (Idle, Walk, Attack)
            string[] phases = { "Idle", "Walk", "Attack" };
            int frameIdx = 0;
            foreach (string phase in phases)
            {
                foreach (var f in foes)
                    if (f.model) PlayChar(f.model, phase, 1.0f, true);
                for (int k = 0; k < 6; k++)
                {
                    // Advance legacy Animation explicitly for deterministic headless frames
                    foreach (var f in foes)
                    {
                        var anim = f.model ? f.model.GetComponentInChildren<Animation>() : null;
                        if (anim && anim[phase] != null)
                        {
                            anim[phase].time = (k / 6f) * Mathf.Max(0.4f, anim[phase].length);
                            anim.Sample();
                        }
                    }
                    yield return null;
                    Still(folder, $"v19_swamp_{frameIdx:00}_{phase.ToLowerInvariant()}");
                    frameIdx++;
                }
            }

            // Keyframe stills for the contact sheet
            foreach (var f in foes)
            {
                var anim = f.model ? f.model.GetComponentInChildren<Animation>() : null;
                if (anim && anim["Attack"] != null) { anim.Play("Attack", PlayMode.StopAll); anim["Attack"].time = anim["Attack"].length * 0.45f; anim.Sample(); }
            }
            yield return null;
            Still(folder, "v19_key_pantano_attack");

            // ---------- 2. CRYPT: Fantasma do Aprendiz (npc_aprendiz) animated Idle ----------
            OpenBook(0);
            for (int a = 0; a < book.areas.Length; a++) cleared.Add(a);
            EnterZone(1);
            foreach (var old in foes) if (old.body) Destroy(old.body.gameObject);
            foes.Clear();

            Vector3 cSpot = hero.position;
            var ghostShow = NativeModel("hi3d/npc_aprendiz", cSpot + new Vector3(0f, 0.1f, 1.5f), world, 1.0f, 180f);
            var gAnim = ghostShow ? SetupCharacterAnim(ghostShow, true) : null;
            if (gAnim && gAnim["Idle"] != null) { gAnim.Play("Idle", PlayMode.StopAll); }

            hero.position = Move(cSpot, new Vector3(0f, 0f, -2.0f));
            forward = Vector3.forward;
            hero.rotation = Quaternion.LookRotation(forward);
            CameraFollow(true);

            for (int k = 0; k < 6; k++)
            {
                if (gAnim && gAnim["Idle"] != null)
                {
                    gAnim["Idle"].time = (k / 6f) * Mathf.Max(0.5f, gAnim["Idle"].length);
                    gAnim.Sample();
                }
                yield return null;
                Still(folder, $"v19_crypt_{k:00}_ghost");
            }
            Still(folder, "v19_key_cripta_fantasma");

            view.targetTexture = null;
            Debug.Log("POCKET V19 OK");
            Application.Quit();
        }

        void TestV19(Action<bool, string> Check)
        {
            string[] sixFoes = { "bruxa_lodo", "sapo_rei", "sapo", "mutuca", "lodao", "lodo" };
            string[] required = { "Idle", "Walk", "Attack", "Death" };

            foreach (string id in sixFoes)
            {
                var clips = LoadCustomClips(id);
                bool hasAll = required.All(r => clips.ContainsKey(r));
                Check(hasAll, $"FBX animado '{id}': clipes embutidos = [{string.Join(", ", clips.Keys)}]");
            }
            var ghostClips = LoadCustomClips("npc_aprendiz");
            Check(ghostClips.ContainsKey("Idle"), $"FBX animado 'npc_aprendiz': clipes embutidos = [{string.Join(", ", ghostClips.Keys)}]");

            // Spawn in Swamp and verify foe.rigged == true and no Rig_Medium bleed
            OpenBook(1);
            foreach (var old in foes) if (old.body) Destroy(old.body.gameObject);
            foes.Clear();
            Vector3 p = ZoneCenter(0);
            Spawn("sapo_rei", p, boss: true);
            Spawn("sapo", p + Vector3.right);
            Spawn("lodo", p + Vector3.left);
            Spawn("lodao", p + Vector3.forward);
            Spawn("morcego", p + Vector3.back); // mutuca
            Spawn("*bruxa", p + Vector3.right * 2f); // bruxa_lodo
            Check(foes.Count == 6 && foes.All(f => f.rigged), $"Pântano: {foes.Count(f => f.rigged)}/6 criaturas animadas com esqueleto próprio (rigged=true)");
            bool noRigMediumBleed = foes.All(f =>
            {
                var anim = f.model ? f.model.GetComponentInChildren<Animation>() : null;
                return anim != null && anim.GetClip("Idle") != null && anim.GetClip("Attack_A") == null;
            });
            Check(noRigMediumBleed, "Nenhuma das 6 criaturas recebeu clipes de Rig_Medium (somente clipes embutidos)");
            Check(ClipWrapMode("Walk") == WrapMode.Loop, "ClipWrapMode('Walk') == WrapMode.Loop");
        }
    }
}
