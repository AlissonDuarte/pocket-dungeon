using System;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        Interactive[] plateOrder;
        Interactive lastPlate;
        int puzzleArea = -1, plateIndex;
        float plateTime;
        bool[] plateLit;
        float plateRushTimer;
        int platePairAnchor = -1;
        Vector3 rideFrom, rideTo;
        float rideTime, rideDuration, rideArc;
        GameObject rideVehicle;

        // Cada livro tem sua própria mecânica na sala "enigma" — nunca repete o desafio de luzes!
        enum EnigmaKind
        {
            Memory,        // L1 Cripta: memória de luzes (única dungeon com Simon Says)
            SwampRush,     // L2 Pântano: corrida nas 4 pedras vivas antes que o lodo afunde (11s)
            MineCircuit,   // L3 Minas: circuito conjugado (pisar alterna a placa e a próxima)
            SunDial,       // L4 Areias: relógio de sol (pisar na placa quando o feixe solar passar por ela)
            FrostStrike,   // L5 Gelo: runas congeladas (golpear/atacar as 4 placas em 14s)
            ForestHold,    // L6 Floresta: ressonância (permanecer 1,2s parado em cada círculo)
            VolcanoValves, // L7 Vulcão: válvulas de magma (pisar aciona jato de lava 1,1s depois — esquive!)
            TowerPairs     // L8 Torre: eixos espelhados (pisar em uma placa e depois na oposta)
        }

        EnigmaKind CurrentEnigmaKind => selectedBook switch
        {
            0 => EnigmaKind.Memory,
            1 => EnigmaKind.SwampRush,
            2 => EnigmaKind.MineCircuit,
            3 => EnigmaKind.SunDial,
            4 => EnigmaKind.FrostStrike,
            5 => EnigmaKind.ForestHold,
            6 => EnigmaKind.VolcanoValves,
            _ => EnigmaKind.TowerPairs
        };

        int CurrentSunDialIndex() =>
            plateOrder == null || plateOrder.Length == 0 ? -1 : Mathf.FloorToInt(areaClock / 1.6f) % plateOrder.Length;

        bool IsPlateSolved(Interactive plate)
        {
            if (plate == null) return false;
            if (plate.used) return true;
            if (plateOrder == null) return false;
            int idx = Array.IndexOf(plateOrder, plate);
            if (idx < 0) return false;
            if (CurrentEnigmaKind == EnigmaKind.Memory) return idx < plateIndex;
            return plateLit != null && idx < plateLit.Length && plateLit[idx];
        }

        bool IsPlateHighlighted(Interactive plate)
        {
            if (plate == null || plate.used || plateOrder == null) return false;
            int idx = Array.IndexOf(plateOrder, plate);
            if (idx < 0) return false;
            switch (CurrentEnigmaKind)
            {
                case EnigmaKind.Memory:
                    if (plateIndex >= plateOrder.Length) return false;
                    int flash = Mathf.FloorToInt(areaClock / 0.65f) % (plateOrder.Length + 2);
                    return idx == flash;
                case EnigmaKind.SunDial:
                    return !IsPlateSolved(plate) && idx == CurrentSunDialIndex();
                case EnigmaKind.TowerPairs:
                    if (platePairAnchor >= 0)
                    {
                        int opp = (platePairAnchor + plateOrder.Length / 2) % plateOrder.Length;
                        return idx == opp && !IsPlateSolved(plate);
                    }
                    return !IsPlateSolved(plate);
                case EnigmaKind.VolcanoValves:
                case EnigmaKind.SwampRush:
                case EnigmaKind.FrostStrike:
                case EnigmaKind.ForestHold:
                    return !IsPlateSolved(plate);
                case EnigmaKind.MineCircuit:
                    return false;
                default:
                    return false;
            }
        }

        string CurrentEnigmaHint(string areaName)
        {
            int total = plateOrder != null ? plateOrder.Length : 4;
            int done = plateOrder != null ? plateOrder.Count(IsPlateSolved) : 0;
            bool inRoom = puzzleArea >= 0 && plateOrder != null && done < total;
            return CurrentEnigmaKind switch
            {
                EnigmaKind.Memory => inRoom
                    ? $"Pise as placas na ordem das luzes ({done + 1}/{total})."
                    : $"Vá até {areaName} e observe a ordem das luzes.",
                EnigmaKind.SwampRush => inRoom
                    ? $"Pise nas {total} pedras antes que o lodo afunde ({done}/{total})."
                    : $"Vá até {areaName} e corra pelas pedras vivas.",
                EnigmaKind.MineCircuit => inRoom
                    ? $"Energize o circuito: acenda todas as {total} placas juntas ({done}/{total})."
                    : $"Vá até {areaName} e acenda todo o circuito dos trilhos.",
                EnigmaKind.SunDial => inRoom
                    ? $"Pise em cada placa enquanto o feixe solar passar por ela ({done}/{total})."
                    : $"Vá até {areaName} e sincronize o relógio de sol.",
                EnigmaKind.FrostStrike => inRoom
                    ? $"Golpeie as {total} runas congeladas para quebrá-las ({done}/{total})."
                    : $"Vá até {areaName} e golpeie as runas congeladas.",
                EnigmaKind.ForestHold => inRoom
                    ? $"Permaneça firme sobre cada círculo rúnico ({done}/{total})."
                    : $"Vá até {areaName} e canalize os círculos rúnicos.",
                EnigmaKind.VolcanoValves => inRoom
                    ? $"Abra as {total} válvulas de magma e esquive dos jatos ({done}/{total})."
                    : $"Vá até {areaName} e libere as válvulas de magma.",
                _ => inRoom
                    ? $"Conecte os pares opostos do mapa ({done}/{total})."
                    : $"Vá até {areaName} e alinhe os eixos espelhados."
            };
        }

        Interactive NextRecommendedPlate()
        {
            if (plateOrder == null || plateOrder.Length == 0) return null;
            switch (CurrentEnigmaKind)
            {
                case EnigmaKind.Memory:
                    return plateIndex < plateOrder.Length ? plateOrder[plateIndex] : null;
                case EnigmaKind.SunDial:
                    int sun = CurrentSunDialIndex();
                    if (sun >= 0 && sun < plateOrder.Length && !IsPlateSolved(plateOrder[sun])) return plateOrder[sun];
                    return plateOrder.FirstOrDefault(p => !IsPlateSolved(p));
                case EnigmaKind.TowerPairs:
                    if (platePairAnchor >= 0)
                    {
                        int opp = (platePairAnchor + plateOrder.Length / 2) % plateOrder.Length;
                        if (!IsPlateSolved(plateOrder[opp])) return plateOrder[opp];
                    }
                    return plateOrder.FirstOrDefault(p => !IsPlateSolved(p));
                case EnigmaKind.MineCircuit:
                    // Se 1 está apagada, pisar na vizinha ou em uma apagada resolve em poucos passos
                    for (int i = 0; i < plateOrder.Length; i++)
                        if (!plateLit[i] && !plateLit[(i + 1) % plateOrder.Length]) return plateOrder[i];
                    for (int i = 0; i < plateOrder.Length; i++)
                        if (!plateLit[i]) return plateOrder[i];
                    return null;
                default:
                    return plateOrder.FirstOrDefault(p => !IsPlateSolved(p));
            }
        }

        void CompleteCurrentEnigma(string message)
        {
            if (plateOrder == null) return;
            plateIndex = plateOrder.Length;
            if (plateLit != null) for (int i = 0; i < plateLit.Length; i++) plateLit[i] = true;
            foreach (var plate in items.Where(x => x.area == puzzleArea && x.kind == "placa")) plate.used = true;
            Say(message, 3.2f);
        }

        void LearnPlates(int area)
        {
            if (puzzleArea == area) return;
            puzzleArea = area; plateIndex = 0; lastPlate = null; plateTime = 0;
            plateRushTimer = 0f; platePairAnchor = -1;

            var found = items.Where(x => x.area == area && x.kind == "placa").ToList();
            if (CurrentEnigmaKind is EnigmaKind.MineCircuit or EnigmaKind.SunDial or EnigmaKind.TowerPairs)
            {
                // Ordena em sentido horário ao redor do centro da sala para vizinhos/pares opostos serem geométricos!
                Vector3 c = found.Count > 0 ? found.Aggregate(Vector3.zero, (a, b) => a + b.position) / found.Count : Vector3.zero;
                plateOrder = found.OrderBy(p => Mathf.Atan2(p.position.z - c.z, p.position.x - c.x)).Take(4).ToArray();
            }
            else
            {
                plateOrder = found.OrderBy(_ => UnityEngine.Random.value).Take(4).ToArray();
            }

            plateLit = new bool[plateOrder.Length];
            if (CurrentEnigmaKind == EnigmaKind.MineCircuit && plateOrder.Length >= 4)
            {
                // Estado inicial solucionável: duas placas alternadas acesas (0 e 2 apagadas ou 0 e 1 acesas)
                plateLit[0] = true; plateLit[1] = true; plateLit[2] = false; plateLit[3] = false;
            }

            string intro = CurrentEnigmaKind switch
            {
                EnigmaKind.Memory => "Observe a ordem das luzes. Pare sobre cada placa.",
                EnigmaKind.SwampRush => "Pedras vivas! Pise nas 4 antes que o lodo afunde tudo.",
                EnigmaKind.MineCircuit => "Circuito dos trilhos! Cada placa alterna a si e à próxima. Acenda as 4.",
                EnigmaKind.SunDial => "Relógio de Sol! Pise em cada placa quando o feixe solar passar por ela.",
                EnigmaKind.FrostStrike => "Runas congeladas! Golpeie as 4 placas para quebrar o gelo.",
                EnigmaKind.ForestHold => "Círculo do Bosque! Permaneça 1 segundo sobre cada placa para canalizar.",
                EnigmaKind.VolcanoValves => "Válvulas de Magma! Pise nas 4 para liberar a pressão — esquive dos jatos!",
                _ => "Eixos Espelhados! Pise em uma placa e depois na placa oposta."
            };
            Say(intro, 4.2f);
        }

        void NotifyHeroAttackNearPlates(Vector3 pos, float reach)
        {
            if (CurrentEnigmaKind != EnigmaKind.FrostStrike || plateOrder == null || plateIndex >= plateOrder.Length) return;
            bool hitAny = false;
            for (int i = 0; i < plateOrder.Length; i++)
            {
                if (plateLit[i]) continue;
                if (Distance(pos, plateOrder[i].position) <= reach + 1.25f)
                {
                    plateLit[i] = true;
                    hitAny = true;
                    if (plateRushTimer <= 0f) plateRushTimer = 14f;
                    Sfx("status_freeze");
                    Burst(plateOrder[i].position + Vector3.up * 0.4f, Ink("9EE8FF"), 10);
                }
            }
            if (!hitAny) return;
            int done = plateLit.Count(x => x);
            plateIndex = done;
            if (done >= plateOrder.Length) CompleteCurrentEnigma("Todas as runas de gelo foram quebradas!");
            else Say($"Runa quebrada ({done}/{plateOrder.Length})!", 1.8f);
        }

        void UpdatePlates(float dt)
        {
            if (plateOrder == null || plateIndex >= plateOrder.Length) return;

            // Timers de expiração para Pântano (SwampRush) e Gelo (FrostStrike)
            if ((CurrentEnigmaKind == EnigmaKind.SwampRush || CurrentEnigmaKind == EnigmaKind.FrostStrike) && plateRushTimer > 0f)
            {
                plateRushTimer -= dt;
                if (plateRushTimer <= 0f && plateLit.Any(x => x) && plateLit.Any(x => !x))
                {
                    for (int i = 0; i < plateLit.Length; i++) plateLit[i] = false;
                    plateIndex = 0;
                    Say(CurrentEnigmaKind == EnigmaKind.SwampRush
                        ? "O lodo cobriu as pedras! Tente mais rápido."
                        : "O gelo recongelou as runas! Golpeie mais rápido.", 3f);
                }
            }

            // Cor visual base das placas no piso
            for (int i = 0; i < plateOrder.Length; i++)
            {
                var r = plateOrder[i].model ? plateOrder[i].model.GetComponentInChildren<Renderer>() : null;
                if (!r) continue;
                bool solved = IsPlateSolved(plateOrder[i]);
                bool hi = IsPlateHighlighted(plateOrder[i]);
                string hex = solved ? "F2B632" : hi ? (CurrentEnigmaKind == EnigmaKind.VolcanoValves ? "FF6A2A" : "7FE4FF") : "A79F9A";
                r.sharedMaterial = MaterialFor(Ink(hex));
            }

            // FrostStrike é resolvido por ataque (NotifyHeroAttackNearPlates), não por pisar
            if (CurrentEnigmaKind == EnigmaKind.FrostStrike) return;

            var standing = plateOrder.FirstOrDefault(p => Distance(hero.position, p.position) < 1.05f &&
                Mathf.Abs(hero.position.y - p.position.y) < .9f);
            if (standing == null) { lastPlate = null; plateTime = 0; return; }
            if (standing == lastPlate) return;

            float holdRequired = CurrentEnigmaKind == EnigmaKind.ForestHold ? 1.15f
                : CurrentEnigmaKind == EnigmaKind.SwampRush || CurrentEnigmaKind == EnigmaKind.VolcanoValves ? 0.16f
                : 0.35f;
            plateTime += dt;
            if (plateTime < holdRequired) return;
            PressPlate(standing);
        }

        void PressPlate(Interactive standing)
        {
            if (plateOrder == null || plateIndex >= plateOrder.Length || standing == lastPlate) return;
            int index = Array.IndexOf(plateOrder, standing);
            if (index < 0) return;

            switch (CurrentEnigmaKind)
            {
                case EnigmaKind.Memory:
                    if (index < plateIndex) return;
                    lastPlate = standing; plateTime = 0;
                    if (index == plateIndex)
                    {
                        plateIndex++; Sfx("ui_coin");
                        if (plateIndex == plateOrder.Length) CompleteCurrentEnigma("Sequência correta!");
                        return;
                    }
                    plateIndex = 0;
                    Schedule(hero.position, forward, 2.2f, 2, .7f, 9 * DamageScale * book.dmg, false, false);
                    Say("Ordem errada. Observe e tente de novo.");
                    break;

                case EnigmaKind.SwampRush:
                    if (plateLit[index]) return;
                    lastPlate = standing; plateTime = 0;
                    plateLit[index] = true;
                    if (plateRushTimer <= 0f) plateRushTimer = 11.5f;
                    Sfx("ui_coin");
                    plateIndex = plateLit.Count(x => x);
                    if (plateIndex >= plateOrder.Length) CompleteCurrentEnigma("Pedras firmes! Passagem liberada.");
                    else Say($"Pedra {plateIndex}/{plateOrder.Length} — rápido!", 1.5f);
                    break;

                case EnigmaKind.MineCircuit:
                    lastPlate = standing; plateTime = 0;
                    int next = (index + 1) % plateOrder.Length;
                    plateLit[index] = !plateLit[index];
                    plateLit[next] = !plateLit[next];
                    Sfx("scene_lever");
                    plateIndex = plateLit.Count(x => x);
                    if (plateIndex >= plateOrder.Length) CompleteCurrentEnigma("Circuito dos trilhos energizado!");
                    else Say($"Circuito: {plateIndex}/{plateOrder.Length} acesas.", 1.5f);
                    break;

                case EnigmaKind.SunDial:
                    if (plateLit[index]) return;
                    lastPlate = standing; plateTime = 0;
                    if (index == CurrentSunDialIndex())
                    {
                        plateLit[index] = true; Sfx("ui_coin");
                        plateIndex = plateLit.Count(x => x);
                        if (plateIndex >= plateOrder.Length) CompleteCurrentEnigma("Relógio de Sol alinhado!");
                        else Say($"Feixe capturado ({plateIndex}/{plateOrder.Length})!", 1.6f);
                    }
                    else
                    {
                        Say("Espere o feixe solar chegar nesta placa!", 1.8f);
                    }
                    break;

                case EnigmaKind.ForestHold:
                    if (plateLit[index]) return;
                    lastPlate = standing; plateTime = 0;
                    plateLit[index] = true; Sfx("ui_coin");
                    Burst(standing.position + Vector3.up * 0.4f, Ink("7EE09B"), 10);
                    plateIndex = plateLit.Count(x => x);
                    if (plateIndex >= plateOrder.Length) CompleteCurrentEnigma("O bosque respondeu ao chamado!");
                    else Say($"Círculo canalizado ({plateIndex}/{plateOrder.Length})!", 1.6f);
                    break;

                case EnigmaKind.VolcanoValves:
                    if (plateLit[index]) return;
                    lastPlate = standing; plateTime = 0;
                    plateLit[index] = true; Sfx("scene_lever");
                    // Jato de lava na válvula 1.1s depois — força o jogador a esquivar!
                    Schedule(standing.position, forward, 2.35f, 2.35f, 1.10f, 10 * DamageScale * book.dmg, false, false, StrikeStyle.Fire);
                    plateIndex = plateLit.Count(x => x);
                    if (plateIndex >= plateOrder.Length) CompleteCurrentEnigma("Válvulas abertas! Pressão de magma liberada.");
                    else Say($"Válvula {plateIndex}/{plateOrder.Length} aberta — saia do jato!", 1.8f);
                    break;

                case EnigmaKind.TowerPairs:
                    if (plateLit[index]) return;
                    lastPlate = standing; plateTime = 0;
                    if (platePairAnchor < 0)
                    {
                        platePairAnchor = index;
                        Sfx("ui_page");
                        Say("Agora pise na placa oposta para fechar o eixo!", 2.2f);
                    }
                    else
                    {
                        int opp = (platePairAnchor + plateOrder.Length / 2) % plateOrder.Length;
                        if (index == opp)
                        {
                            plateLit[platePairAnchor] = true;
                            plateLit[opp] = true;
                            platePairAnchor = -1;
                            Sfx("ui_coin");
                            plateIndex = plateLit.Count(x => x);
                            if (plateIndex >= plateOrder.Length) CompleteCurrentEnigma("Eixos do mapa alinhados!");
                            else Say("Eixo selado! Feche o próximo par oposto.", 2f);
                        }
                        else
                        {
                            platePairAnchor = index;
                            Sfx("ui_page");
                            Say("Essa não é a oposta — novo ponto marcado!", 2f);
                        }
                    }
                    break;
            }
        }

        void Travel(Vector3 destination, bool cart)
        {
            rideFrom = hero.position; rideTo = destination;
            rideTime = 0; rideDuration = cart ? 1.20f : .65f; rideArc = cart ? .72f : 3.7f;
            invincible = rideDuration + .4f;
            if (cart)
                rideVehicle = Box("Carrinho", hero.position + Vector3.down * .3f, new Vector3(1, .6f, 1.5f), Ink("8A6A53"), world);
            Sfx(cart ? "scene_door" : "hero_charge");
        }

        bool UpdateRide(float dt)
        {
            if (rideDuration <= 0) return false;
            rideTime += dt;
            float t = Mathf.Clamp01(rideTime / rideDuration);
            hero.position = Vector3.Lerp(rideFrom, rideTo, t) + Vector3.up * (Mathf.Sin(Mathf.PI * t) * rideArc);
            if (rideVehicle) rideVehicle.transform.position = hero.position + Vector3.down * .32f;
            if (t >= 1) { rideDuration = 0; if (rideVehicle) Destroy(rideVehicle); rideVehicle = null; }
            return true;
        }
    }
}
