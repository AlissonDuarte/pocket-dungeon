using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace PocketDungeon.Editor
{
    /// <summary>
    /// Validador de integracao para os 8 chefes principais do Pocket Dungeon Unity:
    /// verifica rig, SkinnedMeshRenderer, clipes Boss_*, casamento exato de caminhos de ossos
    /// via AnimationUtility.GetCurveBindings e animacao real via Animation.Sample().
    /// </summary>
    public static class PocketBossAnimValidator
    {
        static readonly (string id, string modelRes, string animPackRes, string[] requiredClips)[] BossSpecs =
        {
            ("rei",           "Pocket/Models/hi3d/rei",               "Pocket/Models/boss_anims/boss_rei_anims",           new[] { "Boss_Spawn", "Boss_Idle", "Boss_Move", "Boss_Sweep", "Boss_Slam", "Boss_Rush", "Boss_Summon", "Boss_Phase", "Boss_Death" }),
            ("sapo_rei",      "Pocket/Models/hi3d/sapo_rei",          "Pocket/Models/boss_anims/boss_sapo_rei_anims",      new[] { "Boss_Spawn", "Boss_Idle", "Boss_Move", "Boss_Hop", "Boss_Tongue", "Boss_Slam", "Boss_Flood", "Boss_Phase", "Boss_Death" }),
            ("golem_capataz", "Pocket/Models/worlds/boss_golem",      "Pocket/Models/boss_anims/boss_golem_capataz_anims", new[] { "Boss_Spawn", "Boss_Idle", "Boss_Move", "Boss_Slam", "Boss_Sweep", "Boss_Quake", "Boss_Rush", "Boss_Phase", "Boss_Death" }),
            ("farao",         "Pocket/Models/worlds/boss_pharaoh",    "Pocket/Models/boss_anims/boss_farao_anims",         new[] { "Boss_Spawn", "Boss_Idle", "Boss_Move", "Boss_Sweep", "Boss_Dive", "Boss_Channel", "Boss_Cast", "Boss_Phase", "Boss_Death" }),
            ("rainha",        "Pocket/Models/worlds/boss_queen",      "Pocket/Models/boss_anims/boss_rainha_anims",        new[] { "Boss_Spawn", "Boss_Idle", "Boss_Move", "Boss_CastLine", "Boss_SkyCast", "Boss_Nova", "Boss_Phase", "Boss_Death" }),
            ("ent_anciao",    "Pocket/Models/worlds/boss_ent",        "Pocket/Models/boss_anims/boss_ent_anciao_anims",    new[] { "Boss_Spawn", "Boss_Idle", "Boss_Move", "Boss_DoubleSlam", "Boss_BranchSweep", "Boss_RootChannel", "Boss_Phase", "Boss_Death" }),
            ("ferreiro",      "Pocket/Models/worlds/boss_smith",      "Pocket/Models/boss_anims/boss_ferreiro_anims",      new[] { "Boss_Spawn", "Boss_Idle", "Boss_Move", "Boss_HammerPrep", "Boss_HammerSlam", "Boss_WeaponThrow", "Boss_SwordSlash1", "Boss_SwordSlash2", "Boss_SwordFinisher", "Boss_ChainWhip", "Boss_Phase", "Boss_Death" }),
            ("cartografo",    "Pocket/Models/hi3d/cartografo",        "Pocket/Models/hi3d/cartografo",                     new[] { "Idle", "Walk", "Attack", "Death", "Boss_Spawn", "Boss_Idle", "Boss_Move", "Boss_CastBolt", "Boss_Blast", "Boss_CompassSweep", "Boss_Fold", "Boss_Pull", "Boss_Phase", "Boss_Hit", "Boss_Death" }),
        };

        static string Normalize(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            int pipe = raw.LastIndexOf('|');
            return pipe >= 0 ? raw.Substring(pipe + 1) : raw;
        }

        [MenuItem("Pocket Dungeon/Validar Animações dos 8 Chefes")]
        public static void ValidateBossAnims()
        {
            int failures = 0;
            void Assert(bool ok, string msg)
            {
                if (ok) Debug.Log("[BOSS_ANIM_OK] " + msg);
                else { failures++; Debug.LogError("[BOSS_ANIM_FAIL] " + msg); }
            }

            foreach (var spec in BossSpecs)
            {
                var prefab = Resources.Load<GameObject>(spec.modelRes);
                Assert(prefab != null, $"{spec.id}: prefab carregado ({spec.modelRes})");
                if (!prefab) continue;

                var inst = UnityEngine.Object.Instantiate(prefab);
                inst.name = spec.id + "_Validate";
                try
                {
                    var smr = inst.GetComponentInChildren<SkinnedMeshRenderer>(true);
                    Vector3 worldSize = Vector3.zero;
                    float worldMinY = 0f, worldMaxY = 0f;
                    if (smr != null)
                    {
                        var tmpMesh = new Mesh();
                        smr.BakeMesh(tmpMesh);
                        var verts = tmpMesh.vertices;
                        if (verts.Length > 0)
                        {
                            var m = smr.transform.localToWorldMatrix;
                            var b = new Bounds(m.MultiplyPoint3x4(verts[0]), Vector3.zero);
                            for (int vi = 1; vi < verts.Length; vi++) b.Encapsulate(m.MultiplyPoint3x4(verts[vi]));
                            worldSize = b.size;
                            worldMinY = b.min.y;
                            worldMaxY = b.max.y;
                        }
                        UnityEngine.Object.DestroyImmediate(tmpMesh);
                    }
                    Assert(smr != null && smr.bones != null && smr.bones.Length > 0 && worldSize.y > 0.5f,
                        $"{spec.id}: SkinnedMeshRenderer ativo com {smr?.bones?.Length ?? 0} ossos (worldSize=({worldSize.x:0.00},{worldSize.y:0.00},{worldSize.z:0.00})m Y=[{worldMinY:0.00},{worldMaxY:0.00}])");

                    var rawClips = Resources.LoadAll<AnimationClip>(spec.animPackRes);
                    var clipMap = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
                    foreach (var c in rawClips)
                    {
                        if (!c || c.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase)) continue;
                        string key = Normalize(c.name);
                        if (!clipMap.ContainsKey(key)) clipMap[key] = c;
                    }

                    // Valida também clipes originais do Sapo Rei intactos (invariante TestV19)
                    if (spec.id == "sapo_rei")
                    {
                        var origClips = Resources.LoadAll<AnimationClip>("Pocket/Models/hi3d/sapo_rei")
                            .Where(c => c && !c.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                            .Select(c => Normalize(c.name)).ToHashSet(StringComparer.OrdinalIgnoreCase);
                        bool origOk = new[] { "Idle", "Walk", "Attack", "Death" }.All(origClips.Contains);
                        Assert(origOk, $"sapo_rei: 4 clipes originais preservados [{string.Join(", ", origClips)}]");
                    }

                    var anim = inst.GetComponentInChildren<Animation>(true) ?? inst.AddComponent<Animation>();
                    anim.playAutomatically = false;

                    int missingClips = 0;
                    int totalBindings = 0;
                    int missingPaths = 0;
                    var sampleMissing = new List<string>();

                    foreach (string req in spec.requiredClips)
                    {
                        if (!clipMap.TryGetValue(req, out var clip) || clip == null)
                        {
                            missingClips++;
                            Assert(false, $"{spec.id}: clipe obrigatorio ausente '{req}'");
                            continue;
                        }
                        Assert(clip.legacy && clip.length > 0.1f, $"{spec.id}: '{req}' legacy={clip.legacy} dur={clip.length:0.00}s");

                        var bindings = AnimationUtility.GetCurveBindings(clip);
                        foreach (var b in bindings)
                        {
                            if (string.IsNullOrEmpty(b.path)) continue;
                            totalBindings++;
                            if (inst.transform.Find(b.path) == null)
                            {
                                missingPaths++;
                                if (sampleMissing.Count < 4) sampleMissing.Add($"{req}:{b.path}");
                            }
                        }

                        if (anim.GetClip(req) == null) anim.AddClip(clip, req);
                    }

                    Assert(missingClips == 0 && totalBindings > 0 && missingPaths == 0,
                        $"{spec.id}: {spec.requiredClips.Length} clipes, {totalBindings} curvas ligadas, {missingPaths} caminhos quebrados" +
                        (sampleMissing.Count > 0 ? $" (ex: {string.Join(", ", sampleMissing)})" : ""));

                    // Prova dinamica: amostra Boss_Move em 0% vs 35% e confirma rotacao real de ossos!
                    if (anim.GetClip("Boss_Move") != null && smr != null && smr.bones.Length > 1)
                    {
                        anim.Play("Boss_Move", PlayMode.StopAll);
                        var st = anim["Boss_Move"];
                        st.time = 0f; anim.Sample();
                        var rots0 = smr.bones.Select(b => b ? b.localRotation : Quaternion.identity).ToArray();
                        var wpos0 = smr.bones.Select(b => b ? b.position : Vector3.zero).ToArray();

                        st.time = st.length * 0.35f; anim.Sample();
                        float maxAngle = 0f;
                        float maxDeltaWorldPos = 0f;
                        for (int i = 0; i < smr.bones.Length; i++)
                        {
                            if (!smr.bones[i]) continue;
                            maxAngle = Mathf.Max(maxAngle, Quaternion.Angle(rots0[i], smr.bones[i].localRotation));
                            maxDeltaWorldPos = Mathf.Max(maxDeltaWorldPos, Vector3.Distance(wpos0[i], smr.bones[i].position));
                        }
                        Assert(maxAngle > 3.0f || maxDeltaWorldPos > 0.01f,
                            $"{spec.id}: Boss_Move deforma ossos de verdade (maxRot={maxAngle:0.0}deg, maxWorldDisp={maxDeltaWorldPos:0.000}m)");
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(inst);
                }
            }

            if (failures > 0)
                throw new Exception($"BOSS_ANIM_VALIDATION_FAILED ({failures} falhas)");
            Debug.Log("BOSS_ANIM_VALIDATION_ALL_PASS (8/8 chefes)");
        }

        /// <summary>
        /// Gera um player temporario sem chamar Prepare() (nao altera Library.unity nem materiais)
        /// para rodar -pdtest boss_anims / v19 / v24 em runtime real.
        /// </summary>
        public static void BuildVerifyPlayerOnly()
        {
            ValidateBossAnims();
            string dest = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                @".gemini\antigravity-acp\brain\36020870-989b-4016-b9d8-d0574d7926c7\scratch\verify_player\PocketVerify.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            var build = BuildPipeline.BuildPlayer(new[] { "Assets/Pocket/Library.unity" }, dest, BuildTarget.StandaloneWindows64, BuildOptions.None);
            if (build.summary.result != BuildResult.Succeeded)
                throw new Exception("BuildVerifyPlayerOnly failed: " + build.summary.result);
            Debug.Log("VERIFY_PLAYER_OK " + dest);
        }
    }
}
