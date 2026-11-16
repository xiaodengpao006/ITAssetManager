using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ITAssetManager
{
    /// <summary>
    /// CMDB 拓扑关联与故障影响面推演服务 (CI Graph & Impact Analysis Engine)
    /// 解决痛点：
    /// 1. 资产孤立平铺记账，交换机/宿主机故障时无法评估上下游受损面；
    /// 2. 多跳图遍历算法（BFS Graph Traversal）推演级联影响；
    /// 3. 数字化业务连续性与停机维护风险评估。
    /// </summary>
    public class CiRelationshipService
    {
        private readonly CiRelationshipRepository _repo;
        private readonly AssetRepository _assetRepo;

        public CiRelationshipService(CiRelationshipRepository? repo = null, AssetRepository? assetRepo = null)
        {
            _repo = repo ?? new CiRelationshipRepository();
            _assetRepo = assetRepo ?? new AssetRepository();
        }

        public async Task<List<CiRelationship>> GetAllRelationshipsAsync()
        {
            return await _repo.GetAllRelationshipsAsync();
        }

        public async Task<bool> CreateRelationshipAsync(CiRelationship rel)
        {
            if (string.IsNullOrWhiteSpace(rel.SourceSwNo) || string.IsNullOrWhiteSpace(rel.TargetSwNo))
                return false;
            return await _repo.AddRelationshipAsync(rel);
        }

        public async Task<bool> DeleteRelationshipAsync(int relationId)
        {
            return await _repo.DeleteRelationshipAsync(relationId);
        }

        /// <summary>
        /// 核心多跳图遍历算法：推演指定资产发生断电、当机或停机维护时的级联影响面
        /// </summary>
        public async Task<CiImpactAnalysisReport> AnalyzeFailureImpactAsync(string rootSwNo, int maxDepth = 4)
        {
            var report = new CiImpactAnalysisReport
            {
                RootSwNo = rootSwNo,
                GeneratedAt = DateTime.Now
            };

            var rootAsset = await _assetRepo.GetAssetBySwNoAsync(rootSwNo);
            report.RootAssetName = rootAsset != null ? $"{rootAsset.HostName} ({rootAsset.Model})" : rootSwNo;

            var allRelations = await _repo.GetAllRelationshipsAsync();

            // BFS 宽度优先遍历
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { rootSwNo };
            var queue = new Queue<(string SwNo, int Depth, string Path)>();
            queue.Enqueue((rootSwNo, 0, rootSwNo));

            var impactedNodes = new List<CiImpactedNode>();
            var affectedDepts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                if (current.Depth >= maxDepth) continue;

                // 查找以当前节点为 Source 或 Target 的关联边（双向影响分析）
                var downstreamEdges = allRelations.Where(r => r.SourceSwNo.Equals(current.SwNo, StringComparison.OrdinalIgnoreCase)).ToList();

                foreach (var edge in downstreamEdges)
                {
                    string target = edge.TargetSwNo;
                    if (!visited.Contains(target))
                    {
                        visited.Add(target);
                        int nextDepth = current.Depth + 1;
                        string nextPath = $"{current.Path} ──[{edge.RelationType}]──> {target}";

                        var targetAsset = await _assetRepo.GetAssetBySwNoAsync(target);
                        string dept = targetAsset?.Department ?? "未知部门";
                        if (!string.IsNullOrWhiteSpace(dept)) affectedDepts.Add(dept);

                        string severity = nextDepth switch
                        {
                            1 => edge.ImpactWeight >= 8 ? "严重" : "中度",
                            2 => edge.ImpactWeight >= 7 ? "中度" : "轻微",
                            _ => "轻微"
                        };

                        impactedNodes.Add(new CiImpactedNode
                        {
                            SwNo = target,
                            AssetName = targetAsset != null ? $"{targetAsset.HostName} ({targetAsset.DeviceType})" : target,
                            DeviceType = targetAsset?.DeviceType ?? "设备",
                            Department = dept,
                            OwnerName = targetAsset?.OwnerName ?? "未指定",
                            Depth = nextDepth,
                            RelationPath = nextPath,
                            SeverityLevel = severity
                        });

                        queue.Enqueue((target, nextDepth, nextPath));
                    }
                }
            }

            report.ImpactedNodes = impactedNodes;
            report.TotalImpactedCount = impactedNodes.Count;
            report.DirectImpactedCount = impactedNodes.Count(n => n.Depth == 1);
            report.IndirectImpactedCount = impactedNodes.Count(n => n.Depth > 1);
            report.ImpactedDepartments = affectedDepts.ToList();

            // 风险等级评估
            if (report.TotalImpactedCount >= 10 || impactedNodes.Any(n => n.SeverityLevel == "严重"))
                report.RiskLevel = "极高";
            else if (report.TotalImpactedCount >= 5)
                report.RiskLevel = "高";
            else if (report.TotalImpactedCount >= 1)
                report.RiskLevel = "中";
            else
                report.RiskLevel = "低 (独立节点)";

            return report;
        }
    }
}
