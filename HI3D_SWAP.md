# Pontos de troca Hi3D

Solte o modelo em `Assets/Resources/Pocket/Models/hi3d/<id>.fbx` (ou .prefab). Na próxima execução ele substitui o modelo atual, sem mudar código. Se o arquivo não existir, o jogo usa o modelo atual.

| id | Onde entra | Modelo atual |
|---|---|---|
| rato, morcego, carcereiro, rei, fauna_escaravelho | inimigos da Cripta (pelo `id` do atlas) | KayKit / Godot |
| lodo, lodinho, sapo, mutuca, bruxa, lodao, sapo_rei, fauna_libelula, fauna_peixe_lama | inimigos do Pântano | Godot |
| pet_sapo_cartola | pet | Godot |
| npc_escudeiro | missão 1.2, preso na cela | adventurers/Rogue |
| npc_aprendiz | missão 1.3, fantasma | worlds/ghost |
| npc_herborista | missão 2.2 | adventurers/Mage |

- Inimigos: altura ajustada para 1,7 m × escala do atlas (`PocketCombat.Spawn`).
- NPCs: tamanho do `Put` × 1,32 (residentes), animação Idle_A se o rig for compatível com KayKit.
- Código: `Swap(id, fallback)` em `PocketV15Scenery.cs`.
