using System;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        void TestWeaponGrip(Action<bool, string> check)
        {
            journal = new Journal(); OpenBook(0);
            runArm = ""; runShield = "10:Escudo de Torre";
            foreach (int index in new[] { 6, 7, 8, 11, 14, 15, 17, 20, 22, 23 })
            {
                journal.equippedBook[0] = index / 3; journal.equippedTier[0] = index % 3;
                RefreshHeroWeapons();
                check(RunShield == null && costume.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh == shieldlessHero,
                    $"{atlas.gear[index/3].arma[index%3]}: sem escudo visual nem bônus");
                check(runWeapon.GetComponent<PocketSupportGrip>() is { shoulder: not null, elbow: not null, hand: not null }, "Mão de apoio encontra os ossos");
                check(Arm.damage == 1f && ArmBonus == 1f, "Dano e comportamento do equipamento preservados");
            }
            journal.equippedBook[0] = 0; journal.equippedTier[0] = 0;
            RefreshHeroWeapons();
            check(RunShield != null && costume.GetComponentsInChildren<Transform>().Any(t => t.name == "ArmaEsq"), "Troca para uma mão restaura escudo equipado");
            runShield = ""; RefreshHeroWeapons();
            check(costume.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh == swordlessHero, "Escudo básico restaurado com uma mão");
            runShield = "10:Escudo de Torre";
            foreach (var ware in Wares.Where(w => w.kind < ShieldTab))
            {
                runArm = ware.id; RefreshHeroWeapons();
                check((RunShield != null) == ArmTypes[ware.kind].oneHand, $"Loja: {ware.name}, escudo coerente");
            }
            for (int index = 0; index < WeaponLooks.Length; index++)
            {
                var fallback = BuildWeapon(index, world, false);
                check(fallback && fallback.GetComponentsInChildren<Renderer>().Length > 0 && LocalBounds(fallback, fallback).size.magnitude > .2f,
                    $"Arma {index}: modelo presente sem Asset Store");
                if (fallback) Destroy(fallback.gameObject);
            }
        }
    }
}
