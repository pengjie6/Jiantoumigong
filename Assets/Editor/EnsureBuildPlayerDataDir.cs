#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using System;
using System.IO;

/// <summary>
/// 修复 BuildPlayerDataGenerator "failed to write output files" 误报。
///
/// 两天排查的全部实证（2026-11-26/27）：
///   - 同一条命令手动运行 100% 成功（含 1974 哨兵 mtime、文件缺失等多种场景）。
///   - 构建中该步骤始终 0s 且无写入；Tundra 会把输出 JSON 戳回 1974 哨兵。
///   - 删 JSON / 预生成 JSON / 未来 mtime / 只删 digestcache / 只删 P-dag 文件集：
///     全部无效——失败状态存在于 Library/Bee 的节点缓存（CachedNodeOutput、
///     dag_derived 等）中，部分清理无法打破。
///   - 唯一被证实能突破的路径：整删 Library/Bee（2026-11-26 18:39 删除后，
///     当次构建生成器真正执行并一路跑到 wasm 链接）。
///
/// 本钩子（IPreprocessBuildWithReport，已证实会在 TTSDK 构建流程中触发）：
///   构建开始前删除整个 Library/Bee + 旧 BuildPlayerData JSON，强制全量重跑。
///   代价：每次构建都是全量（慢几分钟），换来的是稳定可构建。
///   待某次构建完全成功、缓存全部为"成功"状态后，可再放宽为条件删除。
///
/// 本脚本不改动、不关闭 OPS 混淆（Global_Enable_Obfuscation 保持 True）。
/// </summary>
public sealed class EnsureBuildPlayerDataDirHook : IPreprocessBuildWithReport
{
    public int callbackOrder { get { return int.MaxValue; } }

    public void OnPreprocessBuild(BuildReport report)
    {
        try
        {
            string root = Directory.GetCurrentDirectory();
            string bee = Path.Combine(root, "Library", "Bee");

            // 1) 删除整个 Library/Bee（节点缓存 + dag + digestcache 全部）
            if (Directory.Exists(bee))
            {
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    try { Directory.Delete(bee, true); break; }
                    catch { System.Threading.Thread.Sleep(300); }
                }
            }

            // 2) 删除旧 JSON（生成器在文件缺失时必然真正写出）
            foreach (string sub in new[] { "Player", "Editor" })
            {
                string dir = Path.Combine(root, "Library", "BuildPlayerData", sub);
                Directory.CreateDirectory(dir);
                TryDelete(Path.Combine(dir, "RuntimeInitializeOnLoads.json"));
                TryDelete(Path.Combine(dir, "TypeDb-All.json"));
            }

            bool beeGone = !Directory.Exists(bee);
            UnityEngine.Debug.Log("[BuildFix] 已删除 Library/Bee(" + (beeGone ? "成功" : "部分残留") + ")与旧 JSON，本次全量重建");
        }
        catch (Exception e)
        {
            UnityEngine.Debug.LogWarning("[BuildFix] 异常: " + e.Message);
        }
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }
}
#endif
