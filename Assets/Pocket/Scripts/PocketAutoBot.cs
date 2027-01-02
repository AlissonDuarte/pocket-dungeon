using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PocketDungeon
{
    // Bot visual de teste ponta a ponta: caminha, interage, resolve enigmas (com visão de dev)
    // e combate usando apenas ataque básico + esquiva, medindo tempo, dano e missões.
    // ADMIN FEATURE: compilado apenas sem POCKET_RELEASE; definir POCKET_RELEASE remove todo o bot no lançamento.
    public sealed partial class PocketGame
    {
#if POCKET_RELEASE
        bool TryStartAutoBotFromArgs(string[] arguments) => false;
        void ResetAutoBotRun() { }
        void TickAutoBotHotkeys() { }
        void TickAutoBotScreens() { }
        void TickAutoBotDialog(float dt) { }
        void TickAutoBot(float dt) { }
        void UpdateAutoBotHud() { }
        void BuildAutoBotHudToggle() { }
        void RefreshAutoBotHudToggle() { }
        void DrawPauseAdminBot(RectTransform body, float y) { }
#else
        bool autoBotActive, autoBotIncludeOptional = true, autoBotGod, autoBotQuitOnFinish, autoBotReported;
        float autoBotSpeed = 1f, autoBotMaxTime = 900f;
        string autoBotOutDir, autoBotStatus = "Pronto";
        float autoBotDialogTimer, autoBotUseCooldown, autoBotAttackPulse;
        float autoBotRealStart, autoBotLastHealth;
        int autoBotLastArea = -1, autoBotLastFoeCount;
        bool autoBotInitedMetrics;

        // Pathfinding & anti-stuck
        List<Vector3> autoBotPath = new();
        Vector3 autoBotPathGoal, autoBotStuckAnchor;
        float autoBotRepathClock, autoBotStuckClock, autoBotNudgeClock;
        Vector2 autoBotNudgeDir;

        // Bell / stealth / mission local state
        bool autoBotBellListened;
        float autoBotBellWait;
        int autoBotPadlockHits, autoBotDiceHits, autoBotCrackHits;

        // Metrics / durability
        float autoBotDamageTaken, autoBotDamageHealed;
        int autoBotVirtualDeaths, autoBotKills, autoBotDodges, autoBotUses;
        readonly Dictionary<int, float> autoBotRoomTime = new();
        readonly HashSet<string> autoBotLoggedQuests = new();
        readonly List<string> autoBotTimeline = new();

        // HUD
        RectTransform autoBotHud;
        Text autoBotHudTitle, autoBotHudBody;
        Image autoBotToggleBg;
        Text autoBotToggleLabel;

        bool TryStartAutoBotFromArgs(string[] arguments)
        {
            int idx = Array.FindIndex(arguments, a => a == "-pdbot" || a == "--pdbot");
            if (idx < 0) return false;

            int bookIdx = 0;
            if (idx + 1 < arguments.Length && !arguments[idx + 1].StartsWith("-"))
            {
                string arg = arguments[idx + 1].Trim().ToLowerInvariant();
                if (!int.TryParse(arg, out bookIdx))
                    bookIdx = arg switch { "cripta" or "crypt" => 0, "pantano" or "swamp" => 1, "mina" or "mine" => 2, "areia" or "sand" => 3, "gelo" or "ice" => 4, "floresta" or "forest" => 5, "vulcao" or "volcano" => 6, "torre" or "tower" => 7, _ => 0 };
            }
            bookIdx = Mathf.Clamp(bookIdx, 0, atlas.books.Length - 1);

            int modeIdx = Array.FindIndex(arguments, a => a == "-pdbot-mode");
            autoBotIncludeOptional = !(modeIdx >= 0 && modeIdx + 1 < arguments.Length && arguments[modeIdx + 1].Trim().ToLowerInvariant() == "main");

            int spdIdx = Array.FindIndex(arguments, a => a == "-pdbot-speed");
            if (spdIdx >= 0 && spdIdx + 1 < arguments.Length && float.TryParse(arguments[spdIdx + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float parsedSpd))
                autoBotSpeed = Mathf.Clamp(parsedSpd, 0.25f, 10f);
            else
                autoBotSpeed = Application.isBatchMode ? 4f : 1.5f;

            autoBotGod = Array.IndexOf(arguments, "-pdbot-god") >= 0;
            autoBotQuitOnFinish = Array.IndexOf(arguments, "-pdbot-quit") >= 0 || Application.isBatchMode;

            int outIdx = Array.FindIndex(arguments, a => a == "-pdbot-out");
            autoBotOutDir = outIdx >= 0 && outIdx + 1 < arguments.Length ? arguments[outIdx + 1] : DefaultQaDir;

            int maxIdx = Array.FindIndex(arguments, a => a == "-pdbot-maxtime");
            if (maxIdx >= 0 && maxIdx + 1 < arguments.Length && float.TryParse(arguments[maxIdx + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float parsedMax))
                autoBotMaxTime = Mathf.Max(30f, parsedMax);

            // Não polui o save do jogador ao rodar via CLI
            previewUnlocked = true;
            Journal.OverrideFilePath = Path.Combine(autoBotOutDir, $"_pdbot_tmp_journal_{bookIdx}.json");
            Directory.CreateDirectory(autoBotOutDir);
            journal = new Journal { gold = 0, unlocked = 8 };

            autoBotActive = true;
            Time.timeScale = autoBotSpeed;
            OpenBook(bookIdx);
            autoBotLog($"Iniciado via CLI: Livro {bookIdx + 1} ({book.title}) | modo={(autoBotIncludeOptional ? "completo" : "obrigatórias")} | vel={autoBotSpeed:0.##}x | imortal={autoBotGod}");
            return true;
        }

        void ResetAutoBotRun()
        {
            missionSequences.Clear();
            autoBotPath.Clear();
            autoBotPathGoal = Vector3.positiveInfinity;
            autoBotRepathClock = autoBotStuckClock = autoBotNudgeClock = 0f;
            autoBotDialogTimer = autoBotUseCooldown = autoBotAttackPulse = 0f;
            autoBotBellListened = false;
            autoBotBellWait = 0f;
            autoBotPadlockHits = autoBotDiceHits = autoBotCrackHits = 0;
            autoBotDamageTaken = autoBotDamageHealed = 0f;
            autoBotVirtualDeaths = autoBotKills = autoBotDodges = autoBotUses = 0;
            autoBotRoomTime.Clear();
            autoBotLoggedQuests.Clear();
            autoBotTimeline.Clear();
            autoBotReported = false;
            autoBotInitedMetrics = false;
            autoBotLastArea = -1;
            autoBotLastFoeCount = 0;
            autoBotRealStart = Time.realtimeSinceStartup;
            autoBotStatus = "Aguardando...";
            if (autoBotHud) { Destroy(autoBotHud.gameObject); autoBotHud = null; }
        }

        void ToggleAutoBot(string source = "UI")
        {
            if (!autoBotActive)
            {
                autoBotActive = true;
                if (mode == 0) OpenBook(selectedBook);
                else if (mode == 5) { mode = 1; BuildPlayUI(); }
                Time.timeScale = autoBotSpeed;
                autoBotLog($"Bot ligado manualmente ({source})");
                Say(Application.isMobilePlatform
                    ? "Bot ligado (toque em BOT para desligar)"
                    : "Bot ligado (F9 parar · F10 vel · F11 imortal · F8 opcionais)", 3.2f);
            }
            else
            {
                autoBotActive = false;
                Time.timeScale = 1f;
                StopTouches();
                if (autoBotHud) autoBotHud.gameObject.SetActive(false);
                Say("Bot desligado", 2f);
            }
            RefreshAutoBotHudToggle();
        }

        void CycleAutoBotSpeed()
        {
            autoBotSpeed = autoBotSpeed < 1.5f ? 2f : autoBotSpeed < 3f ? 4f : 1f;
            if (autoBotActive) Time.timeScale = autoBotSpeed;
            Say($"Bot velocidade: {autoBotSpeed:0}x", 1.8f);
        }

        void ToggleAutoBotGod()
        {
            autoBotGod = !autoBotGod;
            Say($"Bot imortal: {(autoBotGod ? "LIGADO" : "DESLIGADO")}", 1.8f);
        }

        void ToggleAutoBotOptional()
        {
            autoBotIncludeOptional = !autoBotIncludeOptional;
            Say($"Bot missões opcionais: {(autoBotIncludeOptional ? "LIGADAS" : "SÓ OBRIGATÓRIA")}", 2f);
        }

        void BuildAutoBotHudToggle()
        {
            if (captureMode) return;
            autoBotToggleBg = HudRound("Bot", 216, hud.stoneFrame, () => { if (mode == 1) ToggleAutoBot("HUD"); });
            autoBotToggleLabel = Label("BOT", autoBotToggleBg.transform, 0, 0, 96, 94, 20, parchment, true, true);
            RefreshAutoBotHudToggle();
        }

        void RefreshAutoBotHudToggle()
        {
            if (!autoBotToggleBg || !autoBotToggleLabel) return;
            autoBotToggleBg.color = autoBotActive ? new Color(.56f, .40f, .12f, .96f) : HudDark;
            autoBotToggleLabel.color = autoBotActive ? Color.white : new Color(.78f, .74f, .68f, .9f);
            if (!autoBotActive) autoBotToggleLabel.text = "BOT";
            else if (autoBotToggleLabel.text == "BOT" || autoBotShownSpeed != autoBotSpeed) { autoBotShownSpeed = autoBotSpeed; autoBotToggleLabel.text = $"BOT\n{autoBotSpeed:0}x"; }
        }
        float autoBotShownSpeed;

        void DrawPauseAdminBot(RectTransform body, float y)
        {
            if (autoBotActive)
            {
                Secondary("Admin: Bot LIGADO", body, 40, y, 206, 62, () => { ToggleAutoBot("Pausa"); DrawPause(); }, 17, line: golden);
                Secondary($"{autoBotSpeed:0}x", body, 254, y, 78, 62, () => { CycleAutoBotSpeed(); DrawPause(); }, 17);
                Secondary(autoBotGod ? "God" : "Norm", body, 340, y, 80, 62, () => { ToggleAutoBotGod(); DrawPause(); }, 16);
            }
            else
            {
                Secondary("Admin: Bot DESLIGADO", body, 70, y, 320, 62, () => ToggleAutoBot("Pausa"), 18);
            }
        }

        void TickAutoBotHotkeys()
        {
            if (captureMode) return;
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.f9Key.wasPressedThisFrame)
                ToggleAutoBot("F9");
            if (kb.f10Key.wasPressedThisFrame && autoBotActive)
                CycleAutoBotSpeed();
            if (kb.f11Key.wasPressedThisFrame && autoBotActive)
                ToggleAutoBotGod();
            if (kb.f8Key.wasPressedThisFrame && autoBotActive)
                ToggleAutoBotOptional();
        }

        void TickAutoBotScreens()
        {
            if (!autoBotActive) return;

            // Tela de escolha de bênção
            if (mode == 3 && pendingChoices != null && pendingChoices.Length > 0)
            {
                autoBotDialogTimer += Time.unscaledDeltaTime;
                if (autoBotDialogTimer >= (Application.isBatchMode ? 0f : 0.65f))
                {
                    autoBotDialogTimer = 0f;
                    autoBotLog($"Bênção escolhida: {Boons[pendingChoices[0]]}");
                    Bless(pendingChoices[0]);
                }
                return;
            }

            // Diálogo de escolha de NPC (ex: Escudeiro 1.2)
            if (mode == 6 && dialog != null)
            {
                autoBotDialogTimer += Time.unscaledDeltaTime;
                if (autoBotDialogTimer >= (Application.isBatchMode ? 0f : 0.75f))
                {
                    autoBotDialogTimer = 0f;
                    int choice = dialog.title == "Escudeiro" && dialog.options.Length > 1 ? 1 : 0;
                    autoBotLog($"Diálogo '{dialog.title}' -> opção {choice}: {dialog.options[choice].label}");
                    ChooseDialog(choice);
                }
                return;
            }

            // Tela de resultado (vitória/derrota)
            if (mode == 4 && !autoBotReported)
            {
                WriteAutoBotReport(won ? "VITORIA" : "DERROTA");
                if (autoBotQuitOnFinish)
                {
                    Time.timeScale = 1f;
                    Application.Quit(won ? 0 : 1);
                }
            }
        }

        void TickAutoBotDialog(float dt)
        {
            if (!autoBotActive || !questDialogOpen) return;
            autoBotDialogTimer += dt;
            float wait = Application.isBatchMode ? 0.02f : 0.45f;
            if (autoBotDialogTimer >= wait)
            {
                autoBotDialogTimer = 0f;
                AdvanceQuestDialog();
            }
        }

        void TickAutoBot(float dt)
        {
            if (!autoBotActive || !hero || mode != 1) return;

            UpdateAutoBotMetrics(dt);

            if (time >= autoBotMaxTime && !autoBotReported)
            {
                var gProp = mandatory?.props.Find(p => p.live && p.tag == "portão");
                string gInfo = gProp == null ? "gate=null" : $"gate={gProp.position} dist={Distance(hero.position, gProp.position):0.0} routeOpen={RouteOpen(gProp.position)} gateArea={board.Tiles[Board.Key(gProp.position)].area} pathLen={BotFindPath(hero.position, gProp.position).Count}";
                autoBotLog($"Tempo limite atingido ({autoBotMaxTime:0}s) | status='{autoBotStatus}' | pos={hero.position} | area={currentArea} | fighting={fighting} | m11.step={mandatory?.step} | {gInfo}");
                WriteAutoBotReport("TIMEOUT");
                if (autoBotQuitOnFinish)
                {
                    Time.timeScale = 1f;
                    Application.Quit(1);
                }
                autoBotActive = false;
                return;
            }

            if (autoBotGod && health <= 1f)
            {
                autoBotVirtualDeaths++;
                health = maxHealth;
                autoBotLastHealth = health;
                autoBotLog($"Morte virtual #{autoBotVirtualDeaths} (HP restaurado para medir até o fim)");
            }

            // Limpa entradas do frame anterior
            touchMove = Vector2.zero;
            touchAttack = false;
            touchDodge = false;
            touchUse = false;
            autoBotUseCooldown = Mathf.Max(0f, autoBotUseCooldown - dt);
            autoBotAttackPulse = Mathf.Max(0f, autoBotAttackPulse - dt);

            // 1. Combate ativo ou inimigo hostil muito próximo (exceto se estiver na stealth 1.5 perto do gigante?)
            var threat = FindBotCombatTarget();
            if (threat != null)
            {
                DoBotCombat(threat, dt);
                return;
            }

            // 2. Chefe derrotado -> portal final
            int bossArea = Array.FindIndex(book.areas, a => a.type == "chefe");
            if (bossArea >= 0 && cleared.Contains(bossArea))
            {
                var portal = items.Find(i => i.kind == "portal" && !i.used);
                if (portal != null)
                {
                    autoBotStatus = "Entrando no portal de vitória";
                    BotWalkAndUse(portal.position, 2.0f, dt, () => UseNearest());
                    return;
                }
            }

            // 3. Folha inicial (X.0)
            if (Opening && firstLeaf != null)
            {
                autoBotStatus = $"{firstLeaf.id} {firstLeaf.title} -> Ler folha";
                BotWalkTo(firstLeaf.origin, 1.4f, dt, 1f);
                return;
            }

            // 4. Relíquia caída / pedestal / enigma de placas / sala-fonte que destranca o caminho
            Vector3 finalDest = bossArea >= 0 ? ZoneCenter(bossArea) : hero.position;
            if (TryDoGateProgress(finalDest, dt)) return;

            // 5. Missões específicas do Livro 1 (Cripta) — opcionais + secretas + obrigatória
            if (selectedBook == 0 && TryDoCryptMissions(dt)) return;

            // 6. Missão obrigatória genérica (funciona para todos os 8 livros)
            if (mandatory != null && !mandatory.done)
            {
                var mHint = DirectHint(mandatory);
                autoBotStatus = $"{mandatory.id} {mandatory.title}";
                if (TryDoGateProgress(mHint.at, dt)) return;
                if (BotWalkAndUse(mHint.at, 1.9f, dt)) return;
                return;
            }

            // 7. Se a obrigatória já está pronta, ir para a sala do chefe
            if (bossArea >= 0)
            {
                autoBotStatus = $"Indo para o chefe ({book.areas[bossArea].name})";
                if (TryDoGateProgress(ZoneCenter(bossArea), dt)) return;
                BotWalkTo(ZoneCenter(bossArea), 2.5f, dt, 1f);
            }
        }

        Opponent FindBotCombatTarget()
        {
            float searchRange = fighting >= 0 ? 35f : 7.5f;
            return foes.Where(f => f != null && f.hp > 0 && f.body && !f.fleeing)
                .OrderBy(f => Distance(f.body.position, hero.position))
                .FirstOrDefault(f => Distance(f.body.position, hero.position) <= searchRange);
        }

        void DoBotCombat(Opponent foe, float dt)
        {
            Vector3 to = Flat(foe.body.position - hero.position);
            float dist = to.magnitude;
            float reach = Arm.ranged ? 5.8f : Mathf.Max(1.65f, Arm.reach + foe.data.radius - 0.15f);
            autoBotStatus = $"Combate: {foe.data.title ?? foe.data.id} ({Mathf.CeilToInt(foe.hp)}/{Mathf.CeilToInt(foe.max)})";

            // Esquiva básica quando inimigo está prestes a acertar
            bool danger = foe.windup > 0f && foe.windup < 0.28f && dist < 3.4f;
            if (danger && dodgeDelay <= 0f && action == 0)
            {
                Vector3 side = Vector3.Cross(Vector3.up, to.normalized);
                touchMove = new Vector2(side.x, side.z);
                touchDodge = true;
                autoBotDodges++;
                return;
            }

            if (dist > reach)
            {
                BotWalkTo(foe.body.position, reach * 0.85f, dt, 1f);
                return;
            }

            // Dentro do alcance: para, vira para o alvo e ataca
            Vector3 dir = to.normalized;
            touchMove = new Vector2(dir.x, dir.z) * 0.12f;
            if (autoBotAttackPulse <= 0f)
            {
                touchAttack = true;
                autoBotAttackPulse = 0.08f;
            }
        }

        bool TryDoGateProgress(Vector3 destination, float dt)
        {
            // Se há uma relíquia solta no mapa acessível, pega logo
            var looseRelic = items.Find(p => p.kind == "relíquia" && !p.used && RouteOpen(p.position));
            if (looseRelic != null)
            {
                string rName = looseRelic.id >= 0 && looseRelic.id < book.quests.Length ? book.quests[looseRelic.id].item : "relíquia";
                autoBotStatus = $"Pegando {rName}";
                BotWalkAndUse(looseRelic.position, 1.0f, dt);
                return true;
            }

            // Se está carregando uma relíquia e o pedestal está acessível, encaixa
            foreach (int rid in carried)
            {
                var altar = items.Find(p => p.kind == "pedestal" && p.id == rid && !p.used && RouteOpen(p.position));
                if (altar != null)
                {
                    string rName = rid >= 0 && rid < book.quests.Length ? book.quests[rid].item : "relíquia";
                    autoBotStatus = $"Encaixando {rName} no pedestal";
                    BotWalkAndUse(altar.position, 1.9f, dt);
                    return true;
                }
            }

            if (RouteOpen(destination)) return false;

            // Caso contrário, resolve a sala-fonte que está bloqueando
            for (int i = 0; i < book.quests.Length; i++)
            {
                if (delivered.Contains(i) || carried.Contains(i)) continue;
                var q = book.quests[i];
                if (cleared.Contains(q.source)) continue;
                Vector3 srcCenter = ZoneCenter(q.source);
                if (!RouteOpen(srcCenter)) continue;
                var area = book.areas[q.source];

                if (area.type == "enigma")
                {
                    int totalP = plateOrder != null ? plateOrder.Length : 4;
                    int doneP = plateOrder != null ? plateOrder.Count(IsPlateSolved) : 0;
                    autoBotStatus = $"Enigma ({CurrentEnigmaKind}) em {area.name} ({doneP}/{totalP})";
                    if (puzzleArea != q.source || plateOrder == null)
                    {
                        BotWalkTo(srcCenter, 1.8f, dt, 1f);
                        return true;
                    }
                    var nextPlate = NextRecommendedPlate();
                    if (nextPlate != null)
                    {
                        if (CurrentEnigmaKind == EnigmaKind.FrostStrike)
                        {
                            float d = Distance(hero.position, nextPlate.position);
                            if (d > 1.7f) BotWalkTo(nextPlate.position, 1.5f, dt, 1f);
                            else { forward = Flat(nextPlate.position - hero.position).normalized; touchAttack = true; }
                        }
                        else
                        {
                            BotWalkTo(nextPlate.position, 0.35f, dt, 1f);
                        }
                        return true;
                    }
                    return true;
                }

                if (area.type == "bau")
                {
                    var chest = items.Find(p => p.area == q.source && p.kind == "baú" && !p.used);
                    if (chest != null)
                    {
                        autoBotStatus = $"Abrindo baú em {area.name}";
                        BotWalkAndUse(chest.position, 1.85f, dt);
                        return true;
                    }
                }

                autoBotStatus = $"Indo liberar {q.item} em {area.name}";
                BotWalkTo(srcCenter, 2.0f, dt, 1f);
                return true;
            }
            return false;
        }

        bool TryDoCryptMissions(float dt)
        {
            Mission FindM(string id) => missions.Find(m => m.id == id);
            Trigger FindLive(Mission m, string tag) => m?.props.Find(p => p.live && p.tag == tag);

            // 1.3 A Lembrança do Aprendiz (opcional) - falar com fantasma, pegar amuleto no caixão com velas, devolver
            var m13 = FindM("1.3");
            if (autoBotIncludeOptional && m13 != null && m13.Active)
            {
                if (!m13.found)
                {
                    var ghost = FindLive(m13, "fantasma");
                    if (ghost != null && RouteOpen(ghost.position))
                    {
                        autoBotStatus = "1.3 Lembrança -> Falar com fantasma";
                        BotWalkAndUse(ghost.position, 1.85f, dt);
                        return true;
                    }
                }
                else if (m13.step == 0)
                {
                    var coffin = FindLive(m13, "caixão certo");
                    if (coffin != null && RouteOpen(coffin.position))
                    {
                        autoBotStatus = "1.3 Lembrança -> Abrir caixão com velas";
                        BotWalkAndUse(coffin.position, 1.85f, dt);
                        return true;
                    }
                }
                else
                {
                    var ghost = FindLive(m13, "fantasma");
                    if (ghost != null && RouteOpen(ghost.position))
                    {
                        autoBotStatus = "1.3 Lembrança -> Devolver amuleto ao fantasma";
                        BotWalkAndUse(ghost.position, 1.85f, dt);
                        return true;
                    }
                }
            }

            // 1.1 Chave do Ossário (pegar a chave assim que o beco estiver acessível)
            var m11 = FindM("1.1");
            if (m11 != null && m11.Active && m11.step == 0)
            {
                var key = FindLive(m11, "chave");
                if (key != null && RouteOpen(key.position))
                {
                    autoBotStatus = "1.1 Chave do Ossário -> Pegar chave";
                    BotWalkAndUse(key.position, 1.85f, dt);
                    return true;
                }
            }

            // 1.4 Os Sinos da Catacumba (opcional) - ouvir lápide e tocar sinos na ordem correta
            var m14 = FindM("1.4");
            if (autoBotIncludeOptional && m14 != null && m14.Active)
            {
                var stone = FindLive(m14, "lápide musical");
                if (stone != null && RouteOpen(stone.position))
                {
                    if (!autoBotBellListened)
                    {
                        autoBotStatus = "1.4 Sinos -> Ouvir lápide musical";
                        if (BotWalkAndUse(stone.position, 1.85f, dt))
                        {
                            autoBotBellListened = true;
                            autoBotBellWait = 2.8f;
                        }
                        return true;
                    }
                    if (missionSequences.TryGetValue(m14, out var seq))
                    {
                        if (seq.playing >= 0 || autoBotBellWait > 0f)
                        {
                            autoBotBellWait -= dt;
                            autoBotStatus = "1.4 Sinos -> Escutando sequência...";
                            return true;
                        }
                        if (!seq.solved && seq.at < seq.order.Length)
                        {
                            int nextBell = seq.order[seq.at];
                            var bellProp = seq.keys[nextBell];
                            autoBotStatus = $"1.4 Sinos -> Tocar sino {seq.at + 1}/3";
                            BotWalkAndUse(bellProp.position, 1.85f, dt);
                            return true;
                        }
                    }
                }
            }

            // 1.6 O Caixão Dourado (evento) - abrir e vencer emboscada
            var m16 = FindM("1.6");
            if (autoBotIncludeOptional && m16 != null && m16.Active)
            {
                var casket = FindLive(m16, "caixão dourado");
                if (casket != null && casket.use != null && RouteOpen(casket.position))
                {
                    autoBotStatus = "1.6 Caixão Dourado -> Abrir";
                    BotWalkAndUse(casket.position, 1.85f, dt);
                    return true;
                }
            }

            // 1.5 Dorminhoco de Ossos (opcional furtivo) - caminhar DEVAGAR (!Loud)
            var m15 = FindM("1.5");
            if (autoBotIncludeOptional && m15 != null && m15.Active)
            {
                var bounty = FindLive(m15, "baú vigiado");
                if (bounty != null && RouteOpen(bounty.position))
                {
                    autoBotStatus = "1.5 Dorminhoco -> Caminhar devagar até o baú";
                    float speed = Distance(bounty.position, hero.position) < 8f ? 0.42f : 1f;
                    BotWalkAndUse(bounty.position, 1.85f, dt, speed);
                    return true;
                }
            }

            // 1.8 O Dado Esquecido do Mestre (secreta) - bater 3x na lápide "20"
            var m18 = FindM("1.8");
            if (autoBotIncludeOptional && m18 != null && m18.Active)
            {
                var tomb = FindLive(m18, "lápide do dado");
                if (tomb != null && tomb.hit != null && RouteOpen(tomb.position))
                {
                    autoBotStatus = $"1.8 Dado do Mestre -> Golpear lápide ({m18.step}/3)";
                    if (BotWalkAndHit(tomb.position, dt)) autoBotDiceHits++;
                    return true;
                }
            }

            // 1.2 O Escudeiro Medroso (opcional) - quebrar cadeado e escoltar até sala segura
            var m12 = FindM("1.2");
            if (autoBotIncludeOptional && m12 != null && m12.Active)
            {
                if (m12.step == 0)
                {
                    var pad = FindLive(m12, "cadeado");
                    if (pad != null && pad.hit != null && RouteOpen(pad.position))
                    {
                        autoBotStatus = "1.2 Escudeiro -> Quebrar cadeado";
                        if (BotWalkAndHit(pad.position, dt)) autoBotPadlockHits++;
                        return true;
                    }
                }
                else
                {
                    var boy = FindLive(m12, "escudeiro");
                    var g = boy != null ? guides.Find(x => x.prop == boy && !x.ended) : null;
                    if (boy != null && g != null)
                    {
                        autoBotStatus = "1.2 Escudeiro -> Escoltar até a sala segura";
                        BotWalkTo(boy.position, 2.2f, dt, 0.85f);
                        return true;
                    }
                }
            }

            // 1.7 Guia do Escaravelho-Vela (secreta) - acordar e seguir até rachadura, quebrar rachadura
            var m17 = FindM("1.7");
            if (autoBotIncludeOptional && m17 != null && m17.Active)
            {
                var beetle = FindLive(m17, "escaravelho 0");
                var crack = FindLive(m17, "rachadura");
                var g = beetle != null ? guides.Find(x => x.prop == beetle) : null;
                if (g != null && !g.ended && RouteOpen(beetle.position))
                {
                    autoBotStatus = "1.7 Escaravelho-Vela -> Seguir sem bater";
                    BotWalkTo(beetle.position, 2.2f, dt, 0.7f);
                    return true;
                }
                if (crack != null && crack.hit != null && RouteOpen(crack.position))
                {
                    autoBotStatus = "1.7 Escaravelho-Vela -> Quebrar rachadura";
                    if (BotWalkAndHit(crack.position, dt)) autoBotCrackHits++;
                    return true;
                }
            }

            // 1.1 final - abrir o portão do Rei
            if (m11 != null && m11.Active && m11.step >= 1)
            {
                var gate = FindLive(m11, "portão");
                if (gate != null && RouteOpen(gate.position))
                {
                    autoBotStatus = "1.1 Chave do Ossário -> Abrir portão do Rei";
                    BotWalkAndUse(gate.position, 2.0f, dt);
                    return true;
                }
            }

            return false;
        }

        bool BotWalkAndUse(Vector3 target, float stopRadius, float dt, float speedScale = 1f) =>
            BotWalkAndUse(target, stopRadius, dt, null, speedScale);

        bool BotWalkAndUse(Vector3 target, float stopRadius, float dt, Action customUse, float speedScale = 1f)
        {
            if (Distance(hero.position, target) <= stopRadius)
            {
                touchMove = Vector2.zero;
                if (autoBotUseCooldown <= 0f)
                {
                    if (customUse != null) customUse();
                    else touchUse = true;
                    autoBotUses++;
                    autoBotUseCooldown = 0.45f;
                    return true;
                }
                return false;
            }
            BotWalkTo(target, stopRadius * 0.8f, dt, speedScale);
            return false;
        }

        bool BotWalkAndHit(Vector3 target, float dt)
        {
            Vector3 to = Flat(target - hero.position);
            float dist = to.magnitude;
            if (dist <= Mathf.Max(1.6f, Arm.reach))
            {
                Vector3 dir = to.normalized;
                touchMove = new Vector2(dir.x, dir.z) * 0.15f;
                if (autoBotAttackPulse <= 0f)
                {
                    touchAttack = true;
                    autoBotAttackPulse = 0.35f;
                    return true;
                }
                return false;
            }
            BotWalkTo(target, 1.35f, dt, 1f);
            return false;
        }

        void BotWalkTo(Vector3 target, float arriveRadius, float dt, float speedScale)
        {
            if (Distance(hero.position, target) <= arriveRadius)
            {
                touchMove = Vector2.zero;
                return;
            }

            autoBotRepathClock -= dt;
            if (autoBotPath.Count == 0 || Distance(autoBotPathGoal, target) > 1.6f || autoBotRepathClock <= 0f)
            {
                autoBotPath = BotFindPath(hero.position, target);
                autoBotPathGoal = target;
                autoBotRepathClock = 1.25f;
            }

            while (autoBotPath.Count > 1 && Distance(hero.position, autoBotPath[0]) < 1.15f)
                autoBotPath.RemoveAt(0);

            Vector3 next = autoBotPath.Count > 0 ? autoBotPath[0] : target;
            Vector3 delta = Flat(next - hero.position);
            if (delta.sqrMagnitude < 0.0001f) delta = Flat(target - hero.position);
            Vector3 dir = delta.normalized;

            // Anti-travamento simples
            if (autoBotNudgeClock > 0f)
            {
                autoBotNudgeClock -= dt;
                touchMove = autoBotNudgeDir * speedScale;
                return;
            }
            autoBotStuckClock += dt;
            if (autoBotStuckClock >= 0.9f)
            {
                if (Distance(hero.position, autoBotStuckAnchor) < 0.3f)
                {
                    Vector3 side = Vector3.Cross(Vector3.up, dir) * (UnityEngine.Random.value > 0.5f ? 1f : -1f);
                    autoBotNudgeDir = new Vector2(side.x, side.z);
                    autoBotNudgeClock = 0.45f;
                    autoBotRepathClock = 0f;
                }
                autoBotStuckAnchor = hero.position;
                autoBotStuckClock = 0f;
            }

            touchMove = new Vector2(dir.x, dir.z) * speedScale;
        }

        List<Vector3> BotFindPath(Vector3 from, Vector3 to)
        {
            var start = Board.Key(from);
            var goal = Board.Key(to);
            if (start == goal) return new List<Vector3> { to };

            var prev = new Dictionary<Vector2Int, Vector2Int> { [start] = start };
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(start);

            while (queue.Count > 0 && !prev.ContainsKey(goal))
            {
                var key = queue.Dequeue();
                foreach (var d in Board.Directions)
                {
                    var next = key + d;
                    if (prev.ContainsKey(next)) continue;
                    if (!board.Tiles.TryGetValue(next, out var tile) || tile.c == "o") continue;
                    if (!board.Connected(key, next, GateOpen)) continue;
                    if (ConstructionBlocks(board.Center(board.Tiles[key]), board.Center(tile))) continue;
                    prev[next] = key;
                    queue.Enqueue(next);
                }
            }

            var path = new List<Vector3>();
            if (!prev.ContainsKey(goal))
            {
                path.Add(to);
                return path;
            }
            for (var k = goal; k != start; k = prev[k])
                path.Add(board.Center(board.Tiles[k]));
            path.Reverse();
            if (path.Count > 0) path[^1] = to;
            return path;
        }

        void UpdateAutoBotMetrics(float dt)
        {
            if (!autoBotInitedMetrics)
            {
                autoBotInitedMetrics = true;
                autoBotLastHealth = health;
                autoBotLastFoeCount = foes.Count(f => f != null && f.hp > 0);
                autoBotStuckAnchor = hero.position;
            }

            float deltaHp = health - autoBotLastHealth;
            if (deltaHp < -0.01f) autoBotDamageTaken += -deltaHp;
            else if (deltaHp > 0.01f) autoBotDamageHealed += deltaHp;
            autoBotLastHealth = health;

            if (!autoBotRoomTime.ContainsKey(currentArea)) autoBotRoomTime[currentArea] = 0f;
            autoBotRoomTime[currentArea] += dt;

            if (currentArea != autoBotLastArea)
            {
                autoBotLastArea = currentArea;
                string roomName = currentArea >= 0 && currentArea < book.areas.Length ? book.areas[currentArea].name : $"Sala {currentArea}";
                autoBotLog($"Sala: {roomName}");
            }

            // Conta inimigos derrotados
            int liveFoes = foes.Count(f => f != null && f.hp > 0);
            if (liveFoes < autoBotLastFoeCount) autoBotKills += (autoBotLastFoeCount - liveFoes);
            autoBotLastFoeCount = liveFoes;

            // Registra missões concluídas / falhas
            if (firstLeaf != null && firstLeaf.done && autoBotLoggedQuests.Add(firstLeaf.id))
                autoBotLog($"Missão concluída: {firstLeaf.id} {firstLeaf.title}");
            foreach (var m in missions)
            {
                if (m.done && autoBotLoggedQuests.Add(m.id))
                    autoBotLog($"Missão concluída: {m.id} {m.title}");
                else if (m.failed && autoBotLoggedQuests.Add(m.id + ":fail"))
                    autoBotLog($"Missão FALHOU: {m.id} {m.title}");
            }
        }

        void autoBotLog(string line)
        {
            int mins = Mathf.FloorToInt(time / 60f);
            float secs = time % 60f;
            string stamped = $"[{mins:00}:{secs:00.0}] {line}";
            autoBotTimeline.Add(stamped);
            Debug.Log("[PDBOT] " + stamped);
        }

        void WriteAutoBotReport(string outcome)
        {
            autoBotReported = true;
            float realElapsed = Time.realtimeSinceStartup - autoBotRealStart;
            int doneCount = missions.Count(m => m.done) + (firstLeaf != null && firstLeaf.done ? 1 : 0);
            int totalCount = missions.Count + (firstLeaf != null ? 1 : 0);

            var sb = new StringBuilder();
            sb.AppendLine($"# Pocket Dungeon - Relatório do Bot (Livro {selectedBook + 1}: {book.title})");
            sb.AppendLine($"Resultado: {outcome}");
            sb.AppendLine($"Último status: {autoBotStatus}");
            sb.AppendLine($"Modo: {(autoBotIncludeOptional ? "completo (obrigatória + opcionais + secretas)" : "apenas obrigatória")}");
            sb.AppendLine($"Imortal: {(autoBotGod ? "sim" : "não")} | Velocidade: {autoBotSpeed:0.##}x");
            sb.AppendLine($"Tempo de jogo: {time:0.0}s ({Mathf.FloorToInt(time / 60f):00}:{time % 60f:00.0}) | Tempo real: {realElapsed:0.0}s");
            sb.AppendLine($"Missões: {doneCount}/{totalCount}");
            sb.AppendLine($"Durabilidade: HP final {health:0}/{maxHealth:0} | Dano sofrido {autoBotDamageTaken:0.0} | Dano curado {autoBotDamageHealed:0.0} | Mortes virtuais {autoBotVirtualDeaths}");
            sb.AppendLine($"Ações: Inimigos derrotados {autoBotKills} | Esquivas {autoBotDodges} | Interações {autoBotUses}");
            sb.AppendLine();
            sb.AppendLine("## Tempo por sala");
            foreach (var pair in autoBotRoomTime.OrderBy(p => p.Key))
            {
                string name = pair.Key >= 0 && pair.Key < book.areas.Length ? book.areas[pair.Key].name : $"Área {pair.Key}";
                sb.AppendLine($"- {name}: {pair.Value:0.0}s");
            }
            sb.AppendLine();
            sb.AppendLine("## Linha do tempo");
            foreach (var entry in autoBotTimeline) sb.AppendLine("- " + entry);

            string outDir = !string.IsNullOrWhiteSpace(autoBotOutDir) ? autoBotOutDir : DefaultQaDir;
            Directory.CreateDirectory(outDir);
            string reportPath = Path.Combine(outDir, $"pdbot_book{selectedBook + 1}.log");
            File.WriteAllText(reportPath, sb.ToString(), Encoding.UTF8);
            Debug.Log($"[PDBOT] Relatório salvo em: {reportPath} ({outcome})");
        }

        void UpdateAutoBotHud()
        {
            if (!autoBotActive || !ui) return;
            if (!autoBotHud)
            {
                var bg = Fill(ui, 16, 128, 430, 86, NightInk, 0, 1, Card);
                bg.raycastTarget = false;
                autoBotHud = bg.rectTransform;
                autoBotHudTitle = Label("", autoBotHud, 12, 8, 406, 22, 14, golden, true);
                autoBotHudBody = Label("", autoBotHud, 12, 32, 406, 48, 13, parchment, false);
                autoBotHudBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            }
            autoBotHud.gameObject.SetActive(true);
            int done = missions.Count(m => m.done) + (firstLeaf != null && firstLeaf.done ? 1 : 0);
            int total = missions.Count + (firstLeaf != null ? 1 : 0);
            autoBotHudTitle.text = $"BOT {autoBotSpeed:0.#}x  ·  [F9] parar  [F10] vel  [F11] {(autoBotGod ? "imortal" : "normal")}  [F8] {(autoBotIncludeOptional ? "tudo" : "princ.")}";
            autoBotHudBody.text = $"{autoBotStatus}\n{Mathf.FloorToInt(time / 60f):00}:{time % 60f:00}  ·  HP {Mathf.CeilToInt(health)}/{Mathf.CeilToInt(maxHealth)}  ·  Dano {autoBotDamageTaken:0}  ·  Abates {autoBotKills}  ·  Quests {done}/{total}";
        }
#endif
    }
}
