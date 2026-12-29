using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    /// <summary>
    /// Linter deterministico do layout (roda depois da geracao). Confere os contratos do bioma e
    /// escreve no log "POCKET MAPLINT PASS (...)" ou "POCKET MAPLINT FAIL: N" + uma linha "POCKET MAPLINT ERRO" por falha.
    /// </summary>
    public sealed partial class PocketGame
    {
        public bool lastMapLintPassed;
        public readonly List<string> lastMapLintErrors = new();

        void ValidateMapLayout(Transform staticRoot)
        {
            if (!UsesMapContracts) return;
            var errors = lastMapLintErrors;
            errors.Clear();
            var ratio = Contract.ground;
            var walk = book.cells.Where(GroundWalkable).ToList();
            int total = Mathf.Max(1, walk.Count);
            float Share(GroundClass c) => walk.Count(t => GroundOf(t.Key) == c) / (float)total;
            float wild = Share(GroundClass.Wilderness), path = Share(GroundClass.Path), ruin = Share(GroundClass.Ruin);

            // 1) Biome Ground Ratio
            if (wild < ratio.wildernessMin) errors.Add($"ratio: mata {wild:P0} < minimo {ratio.wildernessMin:P0}");
            if (path < ratio.pathMin || path > ratio.pathMax) errors.Add($"ratio: trilha {path:P0} fora de {ratio.pathMin:P0}-{ratio.pathMax:P0}");
            if (ruin < ratio.ruinMin || ruin > ratio.ruinMax) errors.Add($"ratio: ruina {ruin:P0} fora de {ratio.ruinMin:P0}-{ratio.ruinMax:P0}");

            // 2) Trilha continua da entrada ate quests, portoes, mini-chefe, chefe e tesouro
            var seen = new HashSet<Vector2Int> { groundStart };
            var queue = new Queue<Vector2Int>(seen);
            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                foreach (var d in Board.Directions)
                {
                    var next = cur + d;
                    bool bridge = board.Tiles.TryGetValue(next, out var bt) && (bt.bridge || swampDeckFill.Contains(next));
                    if (seen.Contains(next) || (!bridge && (!groundClasses.TryGetValue(next, out var c) || c == GroundClass.Wilderness)) ||
                        !board.Connected(cur, next)) continue;
                    seen.Add(next); queue.Enqueue(next);
                }
            }
            foreach (var target in groundPathTargets.Where(t => !seen.Contains(t)))
            {
                var t = board.Tiles[target];
                errors.Add($"trilha: alvo ({target.x},{target.y}) da area {(t.area >= 0 ? book.areas[t.area].key : "?")} sem trilha ate a entrada");
            }

            // 3) Stamps: todo portao vem de stamp; arquitetura so com 2 alas e socket valido
            foreach (var link in book.joins.Where(l => l.gate >= 0))
            {
                var stamp = mapStamps.FirstOrDefault(s => s.gate == link.gate);
                if (stamp == null) { errors.Add($"stamp: portao {link.gate} sem stamp (estrutura solta)"); continue; }
                if (stamp.architectural && (!stamp.socketOk || stamp.wings < 2))
                    errors.Add($"stamp: portao {link.gate} arquitetonico com {stamp.wings} ala(s) / socket invalido");
            }

            // 4) Nenhum bloqueio invisivel: toda aresta trancada tem barreira visivel
            int boss = System.Array.FindIndex(book.areas, a => a.type == "chefe");
            foreach (var link in book.joins.Where(l => l.gate >= 0 || l.locks is { Length: > 0 }))
                if (!visibleLockEdges.Contains(EdgeKey(link.a.Key, link.b.Key)))
                    errors.Add($"bloqueio invisivel: aresta ({link.a.x},{link.a.z})-({link.b.x},{link.b.z}) trancada sem barreira");

            // 5) Macro: toda aresta de borda emoldurada
            int unframed = 0;
            foreach (var t in book.cells.Where(c => !c.bridge))
                foreach (var d in Board.Directions)
                    if (!board.Tiles.ContainsKey(t.Key + d) && !framedBorderEdges.Contains(EdgeKey(t.Key, t.Key + d)))
                        if (unframed++ < 5) errors.Add($"macro: borda ({t.x},{t.z}) sem moldura");

            // 6) Meso: todo bloco 8x8 m de mata elegivel tem cluster ou isencao registrada
            foreach (var block in walk.GroupBy(t => new Vector2Int(Mathf.FloorToInt(t.x / 2f), Mathf.FloorToInt(t.z / 2f))))
            {
                if (block.Count(t => MesoEligible(t, boss)) < 2) continue;
                if (!mesoBlocks.ContainsKey(block.Key)) errors.Add($"meso: bloco ({block.Key.x * 8},{block.Key.y * 8}) m de mata vazio");
            }
            int exempt = mesoBlocks.Values.Count(v => v != "cluster");
            int filled = mesoBlocks.Count - exempt;
            if (mesoBlocks.Count > 0 && filled < mesoBlocks.Count * .6f)
                errors.Add($"meso: so {filled}/{mesoBlocks.Count} blocos com cluster (isencoes demais)");

            // 7) Cluster meso nunca em cima da trilha ou da ruina
            foreach (var spot in mesoClusterSpots)
                if (GroundOf(Board.Key(spot)) != GroundClass.Wilderness)
                    errors.Add($"meso: cluster em ({spot.x:0.#},{spot.z:0.#}) sobre trilha/ruina");

            // 8) Collider solido sem nada visivel (parede invisivel)
            if (staticRoot)
                foreach (var col in staticRoot.GetComponentsInChildren<Collider>(true))
                    if (!col.isTrigger && !col.GetComponentInChildren<Renderer>() && !col.GetComponentInParent<Renderer>())
                        errors.Add($"colisor invisivel: {col.name} em ({col.transform.position.x:0.#},{col.transform.position.z:0.#})");

            lastMapLintPassed = errors.Count == 0;
            string stats = $"mata={wild:P0} trilha={path:P0} ruina={ruin:P0} stamps={mapStamps.Count} " +
                           $"barreiras={visibleLockEdges.Count} bordas={framedBorderEdges.Count} meso={filled}+{exempt} micro={microScatterCount}";
            if (lastMapLintPassed) Debug.Log($"POCKET MAPLINT PASS ({stats})");
            else
            {
                Debug.LogWarning($"POCKET MAPLINT FAIL: {errors.Count} ({stats})");
                foreach (var e in errors) Debug.LogWarning("POCKET MAPLINT ERRO " + e);
            }
        }
    }
}
