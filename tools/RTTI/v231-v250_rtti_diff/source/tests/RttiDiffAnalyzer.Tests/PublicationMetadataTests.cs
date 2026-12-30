using System.Reflection;
using System.Runtime.CompilerServices;
using RttiDiffAnalyzer.Cli;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class PublicationMetadataTests
{
    private static readonly string Root = FindRoot();

    [TestMethod]
    public void AssemblyMetadataNamesDShadowAndAllRightsReserved()
    {
        var assembly = typeof(Program).Assembly;
        Assert.AreEqual("DShadow", assembly.GetCustomAttribute<AssemblyCompanyAttribute>()!.Company);
        StringAssert.Contains(assembly.GetCustomAttribute<AssemblyCopyrightAttribute>()!.Copyright, "DShadow");
        StringAssert.Contains(assembly.GetCustomAttribute<AssemblyCopyrightAttribute>()!.Copyright, "All Rights Reserved");
    }

    [TestMethod]
    public void RootLicenseContainsApprovedRestrictivePermissions()
    {
        var text = File.ReadAllText(Path.Combine(Root, "LICENSE"));
        StringAssert.StartsWith(text, "Copyright © 2026 DShadow. All Rights Reserved.");
        foreach (var phrase in new[] { "personal use", "unmodified", "re-upload", "redistribution",
            "conversion", "porting", "prior written permission", "Donation Points", "monetisation" })
            StringAssert.Contains(text, phrase);
        StringAssert.Contains(text, "Third-party components");
    }

    [TestMethod]
    public void CreditsDescribeCompatibilityWithoutClaimingDumperCode()
    {
        var notices = File.ReadAllText(Path.Combine(Root, "THIRD-PARTY-NOTICES.md"));
        StringAssert.Contains(notices, "Octavian Dima");
        StringAssert.Contains(notices, "RED4.RTTIDumper");
        StringAssert.Contains(notices, "no RED4.RTTIDumper source code or binary");
        StringAssert.Contains(notices, "licenses/dotnet/LICENSE.txt");
        StringAssert.Contains(notices, "licenses/dotnet/ThirdPartyNotices.txt");
    }

    [TestMethod]
    public void ReleaseScriptsPinWindowsGuiFrameworkAndUnattendedCliSmoke()
    {
        var publish = File.ReadAllText(Path.Combine(Root, "eng", "publish-win-x64.ps1"));
        var verify = File.ReadAllText(Path.Combine(Root, "eng", "verify-release.ps1"));
        StringAssert.Contains(publish, "targetFramework = 'net8.0-windows'");
        StringAssert.Contains(publish, "-p:IncludeNativeLibrariesForSelfExtract=true");
        StringAssert.Contains(verify, "net8.0-windows");
        StringAssert.Contains(verify, "--help");
        Assert.IsFalse(verify.Contains("& $executable`n", StringComparison.Ordinal));
    }

    [TestMethod]
    public void ReleaseScriptsInventoryEveryPublicSchema()
    {
        var publish = File.ReadAllText(Path.Combine(Root, "eng", "publish-win-x64.ps1"));
        var verify = File.ReadAllText(Path.Combine(Root, "eng", "verify-release.ps1"));
        foreach (var schema in new[]
                 {
                     "rtti-diff-report.schema.json",
                     "rtti-diff-manifest.schema.json",
                     "rtti-diff-navigation.schema.json",
                     "rtti-context-pack.schema.json"
                 })
        {
            StringAssert.Contains(publish, schema, $"Publish inventory is missing {schema}.");
            StringAssert.Contains(verify, schema, $"Release verifier is missing {schema}.");
        }
    }

    [TestMethod]
    public void PublicDocumentationDescribesTheFinalV1Contract()
    {
        var readme = File.ReadAllText(Path.Combine(Root, "README.md"));
        var cli = File.ReadAllText(Path.Combine(Root, "docs", "CLI.md"));
        var mcp = File.ReadAllText(Path.Combine(Root, "docs", "MCP.md"));
        var checklist = File.ReadAllText(Path.Combine(Root, "docs", "RELEASE-CHECKLIST.md"));
        var qualification = File.ReadAllText(Path.Combine(Root, "eng", "qualify-real-dumps.ps1"));

        foreach (var phrase in new[] { "**Old**", "**New**", "**Compare**", "fingerprint", "V1.1" })
            StringAssert.Contains(readme, phrase);
        foreach (var schema in new[]
                 {
                     "rtti-diff-report.schema.json", "rtti-diff-manifest.schema.json",
                     "rtti-diff-navigation.schema.json", "rtti-context-pack.schema.json"
                 })
        {
            StringAssert.Contains(readme, schema);
            StringAssert.Contains(checklist, schema);
        }

        StringAssert.Contains(cli, "15-tool");
        StringAssert.Contains(mcp, "Contract version is `1.1`");
        StringAssert.Contains(mcp, "`get_source_fragments`");
        StringAssert.Contains(mcp, "`list_allowed_folders`");
        StringAssert.Contains(checklist, "exactly 15 tools");
        foreach (var scale in new[] { "100%", "150%", "200%" }) StringAssert.Contains(checklist, scale);
        StringAssert.Contains(qualification, "sourceEvidence");
        StringAssert.Contains(qualification, "sourceMetadataUnchanged");
        StringAssert.Contains(qualification, "sourceCopiesInOutput");
    }

    private static string FindRoot([CallerFilePath] string sourceFile = "")
    {
        var directory = new DirectoryInfo(Path.GetDirectoryName(sourceFile)!);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "RTTIDiffAnalyzer.sln"))) directory = directory.Parent;
        return directory?.FullName ?? throw new DirectoryNotFoundException("Repository root not found.");
    }
}
