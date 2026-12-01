using System.IO;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.UnityLinker;

namespace Umpire.Unity.Editor {
    // Unity does not read a link.xml inside a package. This gives the linker the link.xml of Runtime (vsa-template#458).
    sealed class DiLinkXml : IUnityLinkerProcessor {
        public int callbackOrder => 0;

        public string GenerateAdditionalLinkXmlFile(BuildReport report, UnityLinkerBuildPipelineData data) =>
            Path.Combine(UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(DiLinkXml).Assembly).resolvedPath,
                "Runtime", "link.xml");
    }
}
