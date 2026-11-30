using System;
using System.IO;
using Colony.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 在 Unity 编辑器里运行 SmokeChecks。
/// 菜单：Colony / Run Smoke Checks
/// 批处理：Unity -batchmode -nographics -projectPath viewer -executeMethod ColonySmokeBatch.RunBatch -logFile smoke.log
/// 结果写入工作目录的 colony_smoke_result.txt，退出码 0 = 通过，1 = 失败。
/// </summary>
public static class ColonySmokeBatch
{
    [MenuItem("Colony/Run Smoke Checks")]
    public static void RunFromMenu()
    {
        SmokeReport report = SmokeChecks.Run();
        Debug.Log("[ColonySmoke]\n" + report);
        EditorUtility.DisplayDialog("Colony smoke checks", report.ToString(), "OK");
    }

    public static void RunBatch()
    {
        int exitCode = 1;
        try
        {
            SmokeReport report = SmokeChecks.Run();
            string text = report.ToString();
            Console.WriteLine(text);
            File.WriteAllText(Path.Combine(Directory.GetCurrentDirectory(), "colony_smoke_result.txt"), text);
            exitCode = report.Ok ? 0 : 1;
        }
        catch (Exception ex)
        {
            Console.WriteLine("SMOKE EXCEPTION: " + ex);
        }
        EditorApplication.Exit(exitCode);
    }
}
