#if POCKET_DIRECTOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        const int DirectorFps = 30;
        const float DirectorStep = 1f / DirectorFps;
        const float DirectorFinisherTime = 8.4f;
        Opponent directorBoss;
        Opponent[] directorPack;
        float directorTime, directorFinishAt = -1f, directorNextCharge;
        Vector3 directorBossPosition, directorFocus, directorCameraPosition;
        int directorDodges, directorSpells, directorShot = -1;
        bool directorOrbCollected;
        bool directorCharging;
        RenderTexture directorTarget;
        int directorArena;

        bool TryStartDirector(string[] arguments)
        {
            int option = Array.IndexOf(arguments, "--pd-director");
            if (option < 0) return false;

            try
            {
                if (option + 1 >= arguments.Length || arguments[option + 1].StartsWith("-"))
                    throw new ArgumentException("--pd-director requer uma pasta de captura vazia.");
                string folder = Path.GetFullPath(arguments[option + 1]);
                Directory.CreateDirectory(folder);
                if (Directory.EnumerateFileSystemEntries(folder).Any())
                    throw new IOException("A pasta de captura precisa estar vazia.");

                Journal.OverrideFilePath = Path.Combine(folder, "director-journal.json");
                Initialize();
                journal.saveRunOff = true;
                journal.forge[0] = 12;
                journal.forge[1] = 5;
                journal.skill = 1;
                Application.runInBackground = true;
                AudioListener.pause = true;
                QualitySettings.vSyncCount = 0;
                Time.captureDeltaTime = DirectorStep;

                OpenBook(0, 20270101);
                directorArena = fighting = currentArea = Array.FindIndex(book.areas, area => area.type == "chefe");
                Vector3 center = ZoneCenter(fighting);
                var start = book.cells.Where(tile => tile.area == fighting && tile.c != "o"
                    && string.IsNullOrEmpty(tile.up) && !constructionColliders.ContainsKey(tile.Key))
                    .OrderBy(tile => (board.Center(tile) - (center + Vector3.back * 5f)).sqrMagnitude).First();
                hero.position = board.Center(start);
                forward = Flat(center - hero.position).normalized;
                hero.rotation = Quaternion.LookRotation(forward);
                visited.Add(fighting);
                Spawn(book.boss, center, true);
                directorBoss = foes.Single(foe => foe.boss);
                directorBoss.hp = directorBoss.max *= .23f;
                directorBossPosition = directorBoss.body.position;
                directorBoss.body.rotation = Quaternion.LookRotation(-forward);
                RigOf(directorBoss.model).anim.cullingType = AnimationCullingType.AlwaysAnimate;
                directorPack = new Opponent[4];
                string[] pack = { "minion", "guerreiro", "mago", "minion" };
                Vector3 side = Vector3.Cross(Vector3.up, forward);
                for (int i = 0; i < pack.Length; i++)
                {
                    Vector3 point = Move(hero.position, forward * (2.4f + i * .42f) + side * ((i % 2 == 0 ? -1 : 1) * (1f + i * .28f)));
                    Spawn(pack[i], point);
                    var foe = directorPack[i] = foes[^1];
                    foe.hp = foe.max = EffDamage() * (i == 2 ? 1.55f : 1.05f);
                    foe.rest = .25f + i * .13f;
                    foe.body.rotation = Quaternion.LookRotation(Flat(hero.position - point).normalized, Vector3.up);
                    if (foe.rigged) RigOf(foe.model).anim.cullingType = AnimationCullingType.AlwaysAnimate;
                }
                forcedOrbRoll = 0f;

                directorTarget = new RenderTexture(1080, 1920, 24, RenderTextureFormat.ARGB32)
                    { name = "Pocket Director 9x16" };
                if (!directorTarget.Create()) throw new InvalidOperationException("RenderTexture indisponível.");
                view.targetTexture = directorTarget;
                view.aspect = 9f / 16f;
                canvas.gameObject.SetActive(false);
                HudNumbersOnly();
                CameraFollow(true);
                StartCoroutine(RecordDirector(folder));
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                Application.Quit(1);
            }
            return true;
        }

        void ReadDirectorInput(float dt)
        {
            directorTime += DirectorStep;
            touchAttack = touchDodge = false;
            touchMove = Vector2.zero;
            directorOrbCollected |= orbShield > 0f;

            if (directorBoss.hp > 0 && directorBoss.body)
            {
                directorBossPosition = directorBoss.body.position;
                Vector3 toward = Flat(directorBossPosition - hero.position);
                float distance = toward.magnitude;
                toward = distance > .01f ? toward / distance : forward;
                Vector3 side = Vector3.Cross(Vector3.up, toward);
                Vector3 move = Vector3.zero;

                if (directorTime < 3.25f)
                {
                    var add = directorPack.Where(foe => foe.hp > 0 && foe.body)
                        .OrderBy(foe => Distance(foe.body.position, hero.position)).FirstOrDefault();
                    var orb = orbs.FirstOrDefault();
                    Vector3 target = orb != null && !directorOrbCollected ? orb.ground
                        : add != null ? add.body.position : directorBossPosition;
                    Vector3 gap = Flat(target - hero.position);
                    move = gap.sqrMagnitude > .16f ? gap.normalized : Vector3.zero;
                    touchSkill = directorTime >= .32f && cooldown <= dt && add != null;
                    touchAttack = add != null && Distance(add.body.position, hero.position) < Arm.reach + .3f;
                }

                bool finish = directorTime >= DirectorFinisherTime && directorBoss.hp <= journal.Damage * 3.35f;
                if (directorTime >= 3.25f)
                {
                    if (distance > (finish ? 3.5f : Arm.reach * .83f)) move = toward;
                    if (distance < 1.05f && !finish) move = -toward * .65f + side * .4f;
                    touchAttack = !finish && distance < Arm.reach + .23f
                        && (directorTime >= DirectorFinisherTime || directorBoss.hp > journal.Damage * 4.5f);
                    touchSkill = !finish && distance < 5.1f && cooldown <= dt
                        && directorBoss.hp > journal.Damage * 6f;
                }

                if (!directorCharging && directorBoss.windup is > 0f and <= .16f
                    && dodgeDelay - dt <= 0f && action != 3 && action != 4 && distance < 7.5f)
                {
                    // Roll across the warning, toward the center if the side is blocked.
                    if (Distance(Move(hero.position, side * 2.8f), hero.position) < 2.6f) side = -side;
                    move = (side + toward * .28f).normalized;
                    touchDodge = true;
                    touchAttack = false;
                    touchSkill = false;
                    directorDodges++;
                }

                if (finish && !touchDodge && distance < 4.2f && action == 0 && directorTime >= directorNextCharge)
                {
                    move = toward;
                    special = 100;
                    touchSpecial = true;
                    directorCharging = true;
                    directorNextCharge = directorTime + 1.6f;
                    Time.timeScale = .42f;
                }
                if (directorCharging && directorTime >= directorNextCharge)
                {
                    directorCharging = false;
                    Time.timeScale = 1f;
                }

                Vector3 axis = Flat(view.transform.forward).normalized;
                touchMove = new Vector2(Vector3.Dot(move, Vector3.Cross(Vector3.up, axis)), Vector3.Dot(move, axis));
            }
            else if (directorFinishAt < 0f)
            {
                directorFinishAt = directorTime;
                Time.timeScale = .52f;
            }

            bool cast = touchSkill;
            ReadInput(dt, scripted: true);
            if (cast && cooldown > dt) directorSpells++;
        }

        void FrameDirector(bool snap)
        {
            int shot = directorFinishAt >= 0f ? 4 : directorCharging ? 3 : directorTime >= 5f ? 2 : directorTime >= 2.3f ? 1 : 0;
            snap |= shot != directorShot;
            directorShot = shot;
            Vector3 anchor = directorBossPosition;
            if (shot == 0)
            {
                var visible = directorPack.Where(foe => foe.hp > 0 && foe.body).ToArray();
                if (visible.Length > 0)
                    anchor = visible.Aggregate(Vector3.zero, (sum, foe) => sum + foe.body.position) / visible.Length;
            }
            Vector3 midpoint = Vector3.Lerp(hero.position, anchor, .53f);
            Vector3 target = midpoint + Vector3.up * 1.13f;
            float gap = Flat(anchor - hero.position).magnitude;
            float orbit = shot switch { 0 => -16f, 1 => 13f, 2 => 44f, 3 => 22f, _ => 32f };
            Vector3 back = Quaternion.Euler(0f, orbit, 0f) * new Vector3(-.63f, 0f, -.78f);
            Vector3 separation = Flat(anchor - hero.position);
            float across = Mathf.Abs(Vector3.Dot(separation, Vector3.Cross(Vector3.up, back)));
            float depth = Mathf.Abs(Vector3.Dot(separation, back));
            float arm = Mathf.Max(5.9f, (across * .56f + 1.35f) / .23f + depth * .3f);
            float clearArm = ComputeBossCameraArmDist(midpoint, back, directorArena);
            float retreat = Mathf.Min(arm, clearArm);
            Vector3 position = target + back * retreat
                + Vector3.up * (3.35f + .13f * gap + .54f * (arm - retreat));
            float blend = snap ? 1f : 1f - Mathf.Exp(-7f * DirectorStep);
            directorFocus = Vector3.Lerp(directorFocus, target, blend);
            directorCameraPosition = Vector3.Lerp(directorCameraPosition, position, blend);
            view.fieldOfView = 51f;
            view.transform.SetPositionAndRotation(directorCameraPosition,
                Quaternion.LookRotation(directorFocus - directorCameraPosition));
            UpdateBossCameraOcclusion(1f, snap);
            RefreshPopups();
        }

        IEnumerator RecordDirector(string folder)
        {
            var frame = new Texture2D(directorTarget.width, directorTarget.height, TextureFormat.RGB24, false);
            var rect = new Rect(0, 0, frame.width, frame.height);
            var rendered = new WaitForEndOfFrame();
            int number = 0;
            while (directorTime < 27f && mode == 1 && health > 0f)
            {
                yield return rendered;
                if (!SaveDirectorFrame(folder, frame, rect, number++)) break;
                if (directorFinishAt >= 0f && directorTime - directorFinishAt >= 2.1f)
                {
                    int defeated = directorPack.Count(foe => foe.hp <= 0);
                    Debug.Log($"POCKET DIRECTOR OK frames={number} dodges={directorDodges} spells={directorSpells} packDefeated={defeated} shieldOrb={directorOrbCollected} lastBossMove={directorBoss.previous} phase={directorBoss.phase}");
                    Time.timeScale = 1f;
                    Destroy(frame);
                    Application.Quit(directorDodges > 0 && directorSpells > 0 && defeated >= 2
                        && !string.IsNullOrEmpty(directorBoss.previous) && directorCharging ? 0 : 2);
                    yield break;
                }
            }

            Debug.LogError($"POCKET DIRECTOR INCOMPLETE t={directorTime:0.0} heroHP={health:0} bossHP={directorBoss.hp:0} frames={number}");
            Time.timeScale = 1f;
            Destroy(frame);
            Application.Quit(2);
        }

        bool SaveDirectorFrame(string folder, Texture2D frame, Rect rect, int number)
        {
            var previous = RenderTexture.active;
            try
            {
                // Render explicitly, as the offscreen player may skip the camera in its display pass.
                view.Render();
                RenderTexture.active = directorTarget;
                frame.ReadPixels(rect, 0, 0, false);
                frame.Apply(false, false);
                if (number == 0 && !HasDirectorImage(frame))
                    throw new InvalidOperationException("A c?mera do Modo Diretor produziu um quadro vazio.");
                File.WriteAllBytes(Path.Combine(folder, $"frame_{number:D5}.jpg"), frame.EncodeToJPG(94));
                return true;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                return false;
            }
            finally { RenderTexture.active = previous; }
        }

        static bool HasDirectorImage(Texture2D frame)
        {
            for (int y = 0; y < frame.height; y += 48)
                for (int x = 0; x < frame.width; x += 48)
                    if (frame.GetPixel(x, y).maxColorComponent > .04f) return true;
            return false;
        }

        void OnGUI()
        {
            if (directorTarget && Event.current.type == EventType.Repaint)
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), directorTarget, ScaleMode.ScaleToFit, false);
        }
    }
}
#endif
