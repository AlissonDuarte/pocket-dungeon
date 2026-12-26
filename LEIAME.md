# Pocket Dungeon Unity

RPG de ação em tela deitada. Abra **Build/Pocket Dungeon.exe**. A Cripta usa o mapa exportado do Godot. Os outros sete livros usam as geografias autorais de `Tools/compose_geography.py`, com as mesmas quests e encontros do atlas. A progress?o usa regi?es de encontro sobre a geografia cont?nua. Os selos s?o validados em toda a fronteira protegida, inclusive pelas rotas secund?rias.

| Ação | Teclado | Controle |
|---|---|---|
| Andar | WASD ou setas | Analógico esquerdo |
| Ataque, skill, esquiva, especial | J, K, Espaço, I | X, B, A, Y |
| Interagir | E | RB |
| Pausar | Esc | — |

Os mesmos quatro comandos de combate aparecem no touch. Na Biblioteca, escolha o livro, a dificuldade, a build ou a forja. Para inspecionar os oito livros sem liberar progresso, use `"Pocket Dungeon.exe" --tudo`.

O jogo grava `journal.json` na pasta de dados do **Pocket Dungeon Unity**. A posse simulada de pacotes usa `entitlements.json` separado. A seção Edições Especiais demonstra o catálogo e a distinção entre posse e desbloqueio. A simulação de compra só existe em build de desenvolvimento com `--loja-mock`. O catálogo não inclui dungeons adicionais jogáveis, integração comercial ou venda real.

Moedas, cristais e roupas são recolhidos por proximidade. O Guarda-roupa da Biblioteca equipa roupas com efeito visual. No Unity, edite `Assets/Resources/Pocket/Cosmetics.asset` para cadastrar roupas. A fonte Loja fica fora dos drops e usa uma licença simulada. O preço em cristais é cadastral.

## Desenvolver e verificar

- Unity 6000.7.1f1, URP 17.7. Abra o projeto pelo Unity Hub ou rode em lote `-batchmode -nographics -quit -executeMethod PocketDungeon.Editor.PocketBuild.Windows`.
- `Tools/export_atlas.py` lê o projeto Godot e produz os dados do atlas Unity. `Tools/convert_assets.py` converte os modelos locais via Blender em lote. Passe o caminho da origem a cada ferramenta.
- `--verify` verifica o fluxo de relíquias, pedestais, fases de chefe e portal em memória. `--capture <pasta>` gera as imagens em 1600×900 (mapa inteiro e câmera de jogo, `_v8`).
- `--capture-fidelity <pasta>` gera as poses comparáveis ao Godot e os quadros de correr/atacar (`--books-only` gera só os oito livros).
- `--capture-swamp <pasta>` gera apenas `02_pantano_v5.png`, com a mesma câmera da série.
- `-pdtest <cenario>` executa os testes automatizados sem foco/janela (`build_points`, `respec`, `forge`, `dlc_mock`, `save_load`, `death_return`, `loot_pickup`, `wardrobe_equip`, `crystals_split_save`, `perf`, `fast` ou `all`) usando save isolado temporário e grava logs `PASS/FAIL` em `C:\Users\alisson\OpenBot\Shared\GameLab\06_qa\pocket_dungeon\`. Rode `fast` com `-batchmode -nographics` e `perf` (ou `all`) com `-batchmode -force-d3d11`.

## Limites atuais

As salas, ligações e tabelas vieram do Godot. Animações, movimento, câmera e mira do herói seguem os valores do `player.gd`. A implementação Unity ainda simplifica sequências de alguns chefes, armadilhas, enigma de placas e travessias. Efeitos e valores de certas técnicas, bênçãos e bônus de conjuntos ainda precisam de ajuste de paridade. O cenário usa modelos KayKit e Polytope Studio e materiais URP. As poças do Pântano usam o Simple Water Shader URP, de IgniteCoders.

Não foi feita uma campanha humana do início ao fim, teste em celular físico, nem teste de loja real.
