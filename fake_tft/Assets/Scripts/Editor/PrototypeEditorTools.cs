using System.IO;
using TftPrototype.Verification;
using UnityEditor;
using UnityEngine;

namespace TftPrototype.Editor
{
    public static class PrototypeEditorTools
    {
        [MenuItem("TFT Prototype/Run Algorithm Checks")]
        public static void RunChecks()
        {
            string report = AlgorithmChecks.RunAll();
            Directory.CreateDirectory("Documentation");
            File.WriteAllText("Documentation/algorithm-test-results.txt", report);
            Debug.Log(report);
        }
    }
}
