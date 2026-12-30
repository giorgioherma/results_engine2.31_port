#include "Alternative/Config.hpp"
#include "Alternative/Contracts.hpp"
#include "Alternative/DumpRunner.hpp"
#include "Alternative/GamePaths.hpp"
#include "Alternative/IndexBuilder.hpp"
#include "Alternative/ProfileSelection.hpp"
#include "Alternative/ProfilePrompt.hpp"
#include "Alternative/ProfilePromptVisual.hpp"
#include "Alternative/RunSession.hpp"
#include "Alternative/WriterPlan.hpp"
#include "Writers/CheckedFile.hpp"
#include "Writers/IWriter.hpp"

#include <unordered_set>

#define private public
#include "Writers/WolvenKitWriter.hpp"
#undef private

#include "Writers/WolvenKitWriter.cpp"

#include <Windows.h>

#include <nlohmann/json.hpp>

#include <filesystem>
#include <fstream>
#include <functional>
#include <iostream>
#include <iterator>
#include <set>
#include <stdexcept>
#include <string>
#include <vector>

namespace fs = std::filesystem;
using namespace RTTIAlternative;

namespace
{
struct TempDirectory
{
    fs::path path = fs::temp_directory_path() / ("rtti-alternative-tests-" + std::to_string(GetCurrentProcessId()));

    TempDirectory()
    {
        fs::remove_all(path);
        fs::create_directories(path);
    }

    ~TempDirectory()
    {
        std::error_code error;
        fs::remove_all(path, error);
    }
};

void Require(bool aCondition, const std::string& aMessage)
{
    if (!aCondition)
        throw std::runtime_error(aMessage);
}

void TestProfilePromptPaletteUsesApprovedDeepVioletValues()
{
    const auto palette = ProfilePromptPalette();
    Require(palette.background == 0x0D0B12, "wrong prompt background color");
    Require(palette.surface == 0x17131F, "wrong prompt surface color");
    Require(palette.hoverSurface == 0x20182C, "wrong prompt hover color");
    Require(palette.accent == 0x7C3AED, "wrong prompt accent color");
    Require(palette.accentHover == 0x9B6BFF, "wrong prompt accent-hover color");
    Require(palette.primaryText == 0xF5F2FA, "wrong prompt primary-text color");
    Require(palette.secondaryText == 0xA9A2B5, "wrong prompt secondary-text color");
}

void TestProfilePromptLayoutAt96DpiMatchesDesign()
{
    const auto layout = MakeProfilePromptLayout(96);
    Require(layout.windowWidth == 680 && layout.windowHeight == 360, "wrong 96-DPI window size");
    Require(layout.cornerRadius == 16, "wrong 96-DPI corner radius");
    Require(layout.header == PromptRect{24, 16, 632, 48}, "wrong 96-DPI header rectangle");
    Require(layout.body == PromptRect{24, 80, 632, 196}, "wrong 96-DPI body rectangle");
    Require(layout.footer == PromptRect{24, 292, 632, 44}, "wrong 96-DPI footer rectangle");
    Require(layout.explorerCard == PromptRect{24, 116, 306, 140}, "wrong Explorer card rectangle");
    Require(layout.fullCard == PromptRect{350, 116, 306, 140}, "wrong Full card rectangle");
    Require(layout.cancelButton == PromptRect{24, 298, 92, 32}, "wrong Cancel rectangle");
    Require(layout.closeButton == PromptRect{624, 20, 32, 32}, "wrong Close rectangle");
}

void TestProfilePromptLayoutScalesAt144Dpi()
{
    const auto layout = MakeProfilePromptLayout(144);
    Require(layout.windowWidth == 1020 && layout.windowHeight == 540, "wrong 144-DPI window size");
    Require(layout.cornerRadius == 24, "wrong 144-DPI corner radius");
    Require(layout.explorerCard == PromptRect{36, 174, 459, 210}, "wrong scaled Explorer rectangle");
    Require(layout.fullCard == PromptRect{525, 174, 459, 210}, "wrong scaled Full rectangle");
    Require(layout.closeButton == PromptRect{936, 30, 48, 48}, "wrong scaled Close rectangle");
}

void TestProfilePromptCardsNeverOverlapAtSupportedDpi()
{
    for (const std::uint32_t dpi : {96u, 120u, 144u, 168u, 192u})
    {
        const auto layout = MakeProfilePromptLayout(dpi);
        Require(layout.explorerCard.x + layout.explorerCard.width < layout.fullCard.x,
                "profile cards overlap at supported DPI");
        Require(layout.explorerCard.y == layout.fullCard.y &&
                    layout.explorerCard.height == layout.fullCard.height,
                "profile cards are vertically inconsistent");
        Require(layout.fullCard.x + layout.fullCard.width <= layout.windowWidth,
                "Full card exceeds the prompt bounds");
    }
}

void TestProfilePromptRoundRectDiameterPreservesDesignedRadius()
{
    Require(PromptRoundRectDiameter(16) == 32, "16-pixel radius did not become a 32-pixel GDI diameter");
    Require(PromptRoundRectDiameter(24) == 48, "scaled radius did not preserve its GDI diameter");
}

void WriteUtf8(const fs::path& aPath, const std::string& aText)
{
    fs::create_directories(aPath.parent_path());
    std::ofstream stream(aPath, std::ios::binary);
    stream << aText;
}

template<typename TCallable>
void RequireConfigError(TCallable&& aCallable, const fs::path& aForbiddenOutput)
{
    bool threw = false;
    try
    {
        aCallable();
    }
    catch (const ConfigError&)
    {
        threw = true;
    }
    Require(threw, "ConfigError was not thrown");
    Require(!fs::exists(aForbiddenOutput), "invalid config created output before validation");
}

void TestMissingConfigUsesFullPrettyDefaults()
{
    TempDirectory temp;
    const auto config = LoadConfig(temp.path / "missing.json");
    Require(config.schemaVersion == 1, "wrong default schema");
    Require(config.profile == Profile::Full, "wrong default profile");
    Require(config.prettyJson, "pretty JSON must default to true");
    Require(config.warnings.empty(), "missing optional config must not warn");
}

void TestMissingPromptFieldDefaultsFalse()
{
    TempDirectory temp;
    const auto path = temp.path / "legacy.json";
    WriteUtf8(path, R"({"schemaVersion":1,"profile":"explorer","prettyJson":true})");
    const auto config = LoadConfig(path);
    Require(!config.askProfileOnLaunch, "missing askProfileOnLaunch must default to false");
}

void TestPromptTrueAndFalseParse()
{
    TempDirectory temp;
    const auto enabledPath = temp.path / "enabled.json";
    const auto disabledPath = temp.path / "disabled.json";
    WriteUtf8(enabledPath,
              R"({"schemaVersion":1,"profile":"explorer","askProfileOnLaunch":true,"prettyJson":true})");
    WriteUtf8(disabledPath,
              R"({"schemaVersion":1,"profile":"full","askProfileOnLaunch":false,"prettyJson":false})");
    Require(LoadConfig(enabledPath).askProfileOnLaunch, "true askProfileOnLaunch did not parse");
    Require(!LoadConfig(disabledPath).askProfileOnLaunch, "false askProfileOnLaunch did not parse");
}

void TestNonBooleanPromptFailsBeforeOutput()
{
    TempDirectory temp;
    const auto path = temp.path / "invalid-prompt.json";
    const auto output = temp.path / "dumps";
    WriteUtf8(path,
              R"({"schemaVersion":1,"profile":"explorer","askProfileOnLaunch":"yes","prettyJson":true})");
    RequireConfigError([&] { (void)LoadConfig(path); }, output);
}

void TestAtomicSaveRoundTripsAllKnownFields()
{
    TempDirectory temp;
    const auto path = temp.path / "saved.json";
    Config config;
    config.schemaVersion = 1;
    config.profile = Profile::Explorer;
    config.askProfileOnLaunch = true;
    config.prettyJson = false;
    SaveConfigAtomic(path, config);
    const auto loaded = LoadConfig(path);
    Require(loaded.schemaVersion == 1, "saved schema version did not round-trip");
    Require(loaded.profile == Profile::Explorer, "saved profile did not round-trip");
    Require(loaded.askProfileOnLaunch, "saved prompt setting did not round-trip");
    Require(!loaded.prettyJson, "saved prettyJson did not round-trip");
    Require(loaded.warnings.empty(), "saved known fields produced warnings");
}

void TestAtomicSaveFailurePreservesOriginal()
{
    TempDirectory temp;
    const auto destination = temp.path / "config.json";
    const auto marker = destination / "original.txt";
    WriteUtf8(marker, "preserve exactly");
    Config config;
    config.profile = Profile::Explorer;
    config.askProfileOnLaunch = true;
    bool threw = false;
    try
    {
        SaveConfigAtomic(destination, config);
    }
    catch (const ConfigError&)
    {
        threw = true;
    }
    Require(threw, "atomic save failure did not throw ConfigError");
    Require(fs::is_directory(destination), "failed save replaced the original directory");
    std::ifstream stream(marker, std::ios::binary);
    const std::string text{std::istreambuf_iterator<char>(stream), std::istreambuf_iterator<char>()};
    Require(text == "preserve exactly", "failed save changed original content");
}

void TestFullAndExplorerProfilesParse()
{
    TempDirectory temp;
    const auto fullPath = temp.path / "full.json";
    const auto explorerPath = temp.path / "explorer.json";
    WriteUtf8(fullPath, R"({"schemaVersion":1,"profile":"full","prettyJson":false})");
    WriteUtf8(explorerPath, R"({"schemaVersion":1,"profile":"explorer","prettyJson":true})");
    const auto full = LoadConfig(fullPath);
    const auto explorer = LoadConfig(explorerPath);
    Require(full.profile == Profile::Full && !full.prettyJson, "full profile did not parse");
    Require(explorer.profile == Profile::Explorer && explorer.prettyJson, "explorer profile did not parse");
}

void TestUnknownKeyAddsBoundedWarning()
{
    TempDirectory temp;
    const auto path = temp.path / "unknown.json";
    WriteUtf8(path, R"({"schemaVersion":1,"profile":"full","prettyJson":true,"futureOption":42})");
    const auto config = LoadConfig(path);
    Require(config.warnings.size() == 1, "unknown key must add exactly one warning");
    Require(config.warnings[0].code == "CONFIG_UNKNOWN_KEY", "wrong warning code");
    Require(config.warnings[0].message.size() <= 256, "warning is not bounded");
}

void TestInvalidJsonFailsBeforeOutput()
{
    TempDirectory temp;
    const auto path = temp.path / "invalid.json";
    const auto output = temp.path / "dumps";
    WriteUtf8(path, "{");
    RequireConfigError([&] { (void)LoadConfig(path); }, output);
}

void TestUnsupportedSchemaFailsBeforeOutput()
{
    TempDirectory temp;
    const auto path = temp.path / "schema.json";
    const auto output = temp.path / "dumps";
    WriteUtf8(path, R"({"schemaVersion":2,"profile":"full","prettyJson":true})");
    RequireConfigError([&] { (void)LoadConfig(path); }, output);
}

void TestUnknownProfileFailsBeforeOutput()
{
    TempDirectory temp;
    const auto path = temp.path / "profile.json";
    const auto output = temp.path / "dumps";
    WriteUtf8(path, R"({"schemaVersion":1,"profile":"vehicle","prettyJson":true})");
    RequireConfigError([&] { (void)LoadConfig(path); }, output);
}

void TestSchemaDocumentMatchesParserContract()
{
    const auto schemaPath = fs::path(__FILE__).parent_path().parent_path() / "contracts" / "config.schema.json";
    std::ifstream stream(schemaPath, std::ios::binary);
    Require(static_cast<bool>(stream), "configuration schema document is missing");
    const auto schema = nlohmann::json::parse(stream);
    Require(schema["properties"]["schemaVersion"]["const"] == 1, "schema version document drifted");
    Require(schema["properties"]["profile"]["enum"] == nlohmann::json({"full", "explorer"}),
            "profile enum document drifted");
    Require(schema["properties"]["profile"]["default"] == "full", "profile default document drifted");
    Require(schema["properties"]["askProfileOnLaunch"]["default"] == false,
            "askProfileOnLaunch default document drifted");
    Require(schema["properties"]["prettyJson"]["default"] == true, "prettyJson default document drifted");
    Require(schema["additionalProperties"] == true, "schema must remain forward compatible");
}

void TestDisabledSkipsSelectorAndContinuesOnce()
{
    TempDirectory temp;
    Config config;
    config.profile = Profile::Full;
    config.askProfileOnLaunch = false;
    int selectorCalls = 0;
    int continuationCalls = 0;

    const bool continued = SelectProfileAndContinue(
        config,
        temp.path / "config.json",
        [&](Profile) {
            ++selectorCalls;
            return ProfileChoice::Explorer;
        },
        [&](const Config& selected) {
            ++continuationCalls;
            Require(selected.profile == Profile::Full, "disabled prompt changed the stored profile");
        });

    Require(continued, "disabled prompt did not continue");
    Require(selectorCalls == 0, "disabled prompt invoked the selector");
    Require(continuationCalls == 1, "disabled prompt did not continue exactly once");
    Require(!fs::exists(temp.path / "config.json"), "disabled prompt persisted configuration");
}

void TestExplorerPersistsThenContinues()
{
    TempDirectory temp;
    const auto path = temp.path / "config.json";
    Config config;
    config.profile = Profile::Full;
    config.askProfileOnLaunch = true;
    int continuationCalls = 0;

    const bool continued = SelectProfileAndContinue(
        config,
        path,
        [](Profile current) {
            Require(current == Profile::Full, "selector did not receive the stored profile");
            return ProfileChoice::Explorer;
        },
        [&](const Config& selected) {
            ++continuationCalls;
            Require(selected.profile == Profile::Explorer, "continuation did not receive Explorer");
            Require(LoadConfig(path).profile == Profile::Explorer, "Explorer was not persisted before continuation");
        });

    Require(continued, "Explorer selection did not continue");
    Require(continuationCalls == 1, "Explorer selection did not continue exactly once");
    Require(LoadConfig(path).askProfileOnLaunch, "selection disabled the launch prompt");
}

void TestFullPersistsThenContinues()
{
    TempDirectory temp;
    const auto path = temp.path / "config.json";
    Config config;
    config.profile = Profile::Explorer;
    config.askProfileOnLaunch = true;
    int continuationCalls = 0;

    const bool continued = SelectProfileAndContinue(
        config,
        path,
        [](Profile current) {
            Require(current == Profile::Explorer, "selector did not receive the stored profile");
            return ProfileChoice::Full;
        },
        [&](const Config& selected) {
            ++continuationCalls;
            Require(selected.profile == Profile::Full, "continuation did not receive Full");
            Require(LoadConfig(path).profile == Profile::Full, "Full was not persisted before continuation");
        });

    Require(continued, "Full selection did not continue");
    Require(continuationCalls == 1, "Full selection did not continue exactly once");
}

void TestCancelLeavesConfigAndDumpUntouched()
{
    TempDirectory temp;
    const auto path = temp.path / "config.json";
    const auto original = R"({"schemaVersion":1,"profile":"full","askProfileOnLaunch":true,"prettyJson":true})";
    WriteUtf8(path, original);
    Config config = LoadConfig(path);
    int continuationCalls = 0;

    const bool continued = SelectProfileAndContinue(
        config,
        path,
        [](Profile) { return ProfileChoice::Cancelled; },
        [&](const Config&) { ++continuationCalls; });

    Require(!continued, "cancelled selection reported continuation");
    Require(continuationCalls == 0, "cancelled selection started the dump continuation");
    std::ifstream stream(path, std::ios::binary);
    const std::string after{std::istreambuf_iterator<char>(stream), std::istreambuf_iterator<char>()};
    Require(after == original, "cancelled selection changed the configuration bytes");
    Require(!fs::exists(temp.path / "dumps"), "cancelled selection created dump output");
}

void TestSelectorFailureDoesNotContinue()
{
    TempDirectory temp;
    const auto path = temp.path / "config.json";
    const auto original = R"({"schemaVersion":1,"profile":"full","askProfileOnLaunch":true,"prettyJson":true})";
    WriteUtf8(path, original);
    int continuationCalls = 0;
    bool threw = false;
    try
    {
        SelectProfileAndContinue(
            LoadConfig(path),
            path,
            [](Profile) -> ProfileChoice { throw std::runtime_error("selector failure"); },
            [&](const Config&) { ++continuationCalls; });
    }
    catch (const std::runtime_error&)
    {
        threw = true;
    }
    Require(threw, "selector failure was swallowed");
    Require(continuationCalls == 0, "selector failure started the dump continuation");
    std::ifstream stream(path, std::ios::binary);
    const std::string after{std::istreambuf_iterator<char>(stream), std::istreambuf_iterator<char>()};
    Require(after == original, "selector failure changed the configuration");
}

void TestPersistenceFailureDoesNotContinue()
{
    TempDirectory temp;
    const auto path = temp.path / "config.json";
    const auto marker = path / "preserve.txt";
    WriteUtf8(marker, "preserve");
    Config config;
    config.profile = Profile::Full;
    config.askProfileOnLaunch = true;
    int continuationCalls = 0;
    bool threw = false;
    try
    {
        SelectProfileAndContinue(
            config,
            path,
            [](Profile) { return ProfileChoice::Explorer; },
            [&](const Config&) { ++continuationCalls; });
    }
    catch (const ConfigError&)
    {
        threw = true;
    }
    Require(threw, "persistence failure was swallowed");
    Require(continuationCalls == 0, "persistence failure started the dump continuation");
    std::ifstream stream(marker, std::ios::binary);
    const std::string text{std::istreambuf_iterator<char>(stream), std::istreambuf_iterator<char>()};
    Require(text == "preserve", "persistence failure changed the destination");
}

void TestExplorerAndFullMapToCorrectDefaultButtons()
{
    Require(DefaultProfileButtonId(Profile::Explorer) == 1001, "Explorer default button id changed");
    Require(DefaultProfileButtonId(Profile::Full) == 1002, "Full default button id changed");
}

void TestGameRootResolvesOnlyExpectedBinX64ExecutableLayout()
{
    TempDirectory temp;
    const auto root = temp.path / "Cyberpunk 2077";
    const auto executable = root / "bin" / "x64" / "Cyberpunk2077.exe";
    WriteUtf8(executable, "fixture");
    Require(ResolveGameRoot(executable) == fs::weakly_canonical(root), "valid game root did not resolve");

    bool wrongNameRejected = false;
    try { (void)ResolveGameRoot(root / "bin" / "x64" / "Other.exe"); }
    catch (const std::invalid_argument&) { wrongNameRejected = true; }
    Require(wrongNameRejected, "wrong executable name was accepted");

    bool wrongLayoutRejected = false;
    try { (void)ResolveGameRoot(root / "tools" / "Cyberpunk2077.exe"); }
    catch (const std::invalid_argument&) { wrongLayoutRejected = true; }
    Require(wrongLayoutRejected, "wrong executable layout was accepted");
}

void TestGameRootResolutionIgnoresCurrentWorkingDirectory()
{
    TempDirectory temp;
    const auto root = temp.path / "game";
    const auto executable = root / "bin" / "x64" / "Cyberpunk2077.exe";
    const auto unrelated = temp.path / "unrelated";
    WriteUtf8(executable, "fixture");
    fs::create_directories(unrelated);
    const auto original = fs::current_path();
    fs::current_path(unrelated);
    try
    {
        Require(ResolveGameRoot(executable) == fs::weakly_canonical(root), "current directory affected resolution");
    }
    catch (...)
    {
        fs::current_path(original);
        throw;
    }
    fs::current_path(original);
}

ManifestDocument SampleManifest()
{
    ManifestDocument manifest;
    manifest.target = CurrentRuntimeTarget();
    manifest.run.id = "20261029T120000Z-test";
    manifest.run.startedUtc = "2026-10-29T12:00:00Z";
    manifest.run.completedUtc = "2026-10-29T12:00:01Z";
    manifest.run.durationMilliseconds = 1000;
    manifest.run.profile = Profile::Full;
    manifest.run.prettyJson = true;
    manifest.counts = {1, 2, 3, 4, 5, 6};
    manifest.formats = {
        {"rtti-index", "complete", 1, 10}, {"cpp", "complete", 1, 20},
        {"nativedb-json", "complete", 1, 30}, {"csharp", "complete", 1, 40},
        {"json", "complete", 1, 50}, {"text", "complete", 1, 60},
    };
    return manifest;
}

ManifestDocument SampleManifestFor(std::string aRunId)
{
    auto manifest = SampleManifest();
    manifest.run.id = std::move(aRunId);
    return manifest;
}

void WriteJson(const fs::path& aPath, const nlohmann::ordered_json& aDocument)
{
    WriteUtf8(aPath, aDocument.dump());
}

void TestCreateUsesTargetAndIncompleteSuffixWithoutOverwriting()
{
    TempDirectory temp;
    auto session = RunSession::Create(temp.path, "cp2077_2_50", "run-a");
    const auto expected = fs::absolute(temp.path / "cp2077_2_50" / "run-a.incomplete").lexically_normal();
    Require(session.WorkingDirectory() == expected, "working directory path is wrong");
    Require(fs::is_directory(expected), "working directory was not created");
    Require(session.WorkingDirectory().wstring().rfind(fs::absolute(temp.path).lexically_normal().wstring(), 0) == 0,
            "working directory escaped the output root");
}

void TestFinalizeWritesManifestRenamesThenWritesMarker()
{
    TempDirectory temp;
    auto session = RunSession::Create(temp.path, "cp2077_2_50", "run-b");
    const auto working = session.WorkingDirectory();
    WriteUtf8(working / "payload.txt", "payload");
    const auto completed = session.Finalize(SampleManifestFor("run-b"));
    Require(!fs::exists(working), "incomplete directory still exists after finalization");
    Require(fs::exists(completed / "payload.txt"), "payload was not preserved during rename");
    Require(fs::exists(completed / "dump-manifest.json"), "manifest is missing");
    Require(fs::exists(completed / "dump-complete.json"), "completion marker is missing");
    Require(RunSession::IsCompleteRun(completed), "finalized directory was not accepted");
}

void TestIncompleteSuffixRejectsCompleteManifestAndMarker()
{
    TempDirectory temp;
    auto session = RunSession::Create(temp.path, "cp2077_2_50", "run-c");
    const auto working = session.WorkingDirectory();
    WriteJson(working / "dump-manifest.json", ToJson(SampleManifestFor("run-c")));
    WriteJson(working / "dump-complete.json", ToJson(CompletionMarker{"run-c"}));
    Require(!RunSession::IsCompleteRun(working), "incomplete suffix was accepted");
}

void TestMissingMarkerRejectsRenamedDirectory()
{
    TempDirectory temp;
    const auto run = temp.path / "cp2077_2_50" / "run-d";
    WriteJson(run / "dump-manifest.json", ToJson(SampleManifestFor("run-d")));
    Require(!RunSession::IsCompleteRun(run), "renamed directory without marker was accepted");
}

void TestMismatchedRunIdOrSchemaRejectsDirectory()
{
    TempDirectory temp;
    const auto run = temp.path / "cp2077_2_50" / "run-e";
    WriteJson(run / "dump-manifest.json", ToJson(SampleManifestFor("run-e")));
    WriteJson(run / "dump-complete.json", ToJson(CompletionMarker{"other-run"}));
    Require(!RunSession::IsCompleteRun(run), "mismatched marker run ID was accepted");
    auto marker = ToJson(CompletionMarker{"run-e"});
    marker["manifestSchemaVersion"] = 2;
    WriteJson(run / "dump-complete.json", marker);
    Require(!RunSession::IsCompleteRun(run), "mismatched marker schema was accepted");
}

void TestExistingRunCollisionFailsWithoutMutation()
{
    TempDirectory temp;
    const auto collision = temp.path / "cp2077_2_50" / "run-f.incomplete";
    WriteUtf8(collision / "sentinel.txt", "keep");
    bool rejected = false;
    try { (void)RunSession::Create(temp.path, "cp2077_2_50", "run-f"); }
    catch (const std::exception&) { rejected = true; }
    Require(rejected, "existing run collision was accepted");
    std::ifstream sentinel(collision / "sentinel.txt", std::ios::binary);
    std::string value;
    sentinel >> value;
    Require(value == "keep", "existing collision content was mutated");
}

void TestAbandonedSessionPreservesIncompleteEvidence()
{
    TempDirectory temp;
    fs::path working;
    {
        auto session = RunSession::Create(temp.path, "cp2077_2_50", "run-g");
        working = session.WorkingDirectory();
        WriteUtf8(working / "partial.txt", "evidence");
    }
    Require(fs::exists(working / "partial.txt"), "abandoned evidence was deleted");
}

void TestPreviousCompletedRunSurvivesLaterFailure()
{
    TempDirectory temp;
    auto first = RunSession::Create(temp.path, "cp2077_2_50", "run-h1");
    const auto completed = first.Finalize(SampleManifestFor("run-h1"));
    auto second = RunSession::Create(temp.path, "cp2077_2_50", "run-h2");
    auto invalid = SampleManifestFor("wrong-id");
    bool rejected = false;
    try { (void)second.Finalize(invalid); }
    catch (const std::exception&) { rejected = true; }
    Require(rejected, "mismatched manifest run ID was accepted");
    Require(RunSession::IsCompleteRun(completed), "previous completed run was damaged by later failure");
    Require(fs::exists(second.WorkingDirectory()), "later failure did not preserve incomplete evidence");
}

void TestIndexSortsEntitiesAndReferencesOrdinally()
{
    IndexBuilder builder;
    builder.Add({"enum:zeta", "enum", "zeta", std::nullopt, "json/enums/zeta.json", 0, 0, 2,
                 {"gameZ", "gameA"}});
    builder.Add({"class:Alpha", "class", "Alpha", std::nullopt, "json/classes/Alpha.json", 1, 1, 0,
                 {"gameB", "gameA"}});
    const auto index = builder.Build("cp2077_2_50");
    Require(index.entities[0].id == "class:Alpha", "entities are not ordinally sorted");
    Require(index.entities[0].referencedTypes == std::vector<std::string>({"gameA", "gameB"}),
            "references are not ordinally sorted");
}

void TestIndexDeduplicatesRepeatedDirectReferences()
{
    IndexBuilder builder;
    builder.Add({"class:Wrapped", "class", "Wrapped", std::nullopt, "json/classes/Wrapped.json", 2, 1, 0,
                 {"gameLeaf", "gameLeaf", "gameOther", "gameLeaf"}});
    const auto index = builder.Build("cp2077_2_50");
    Require(index.entities[0].referencedTypes == std::vector<std::string>({"gameLeaf", "gameOther"}),
            "repeated leaf references were not deduplicated");
}

void TestIndexKeepsExactCaseInIdsButRejectsWindowsPathCollision()
{
    IndexBuilder builder;
    builder.Add({"class:CaseName", "class", "CaseName", std::nullopt, "json/classes/CaseName.json", 0, 0, 0, {}});
    Require(builder.Build("cp2077_2_50").entities[0].id == "class:CaseName", "entity case was normalized");
    bool collisionRejected = false;
    try
    {
        builder.Add({"class:casename", "class", "casename", std::nullopt, "json/classes/casename.json", 0, 0, 0, {}});
    }
    catch (const ContractError&)
    {
        collisionRejected = true;
    }
    Require(collisionRejected, "Windows ordinal-ignore-case path collision was accepted");
}

void TestIndexRejectsInvalidWindowsFilenameAndTraversalName()
{
    for (const auto& name : {std::string("../escape"), std::string("CON"), std::string("trailing.")})
    {
        IndexBuilder builder;
        bool rejected = false;
        try
        {
            builder.Add({"class:" + name, "class", name, std::nullopt, "json/classes/" + name + ".json", 0, 0, 0, {}});
        }
        catch (const ContractError&)
        {
            rejected = true;
        }
        Require(rejected, "invalid Windows/traversal entity name was accepted: " + name);
    }
}

void TestIndexCountsDeclaredMembersOnly()
{
    IndexBuilder builder;
    builder.Add({"class:Child", "class", "Child", "Base", "json/classes/Child.json", 2, 3, 0, {"DirectLeaf"}});
    const auto child = builder.Build("cp2077_2_50").entities[0];
    Require(child.parent == std::optional<std::string>("Base"), "immediate parent was lost");
    Require(child.propertyCount == 2 && child.functionCount == 3, "declared member counts changed");
    Require(child.referencedTypes == std::vector<std::string>({"DirectLeaf"}), "inherited references were introduced");
}

void TestIndexRepresentsClassEnumAndBitfieldWithExactDocumentPaths()
{
    IndexBuilder builder;
    builder.Add({"class:gameA", "class", "gameA", std::nullopt, "json/classes/gameA.json", 0, 0, 0, {}});
    builder.Add({"enum:gameE", "enum", "gameE", std::nullopt, "json/enums/gameE.json", 0, 0, 4, {}});
    builder.Add({"bitfield:gameB", "bitfield", "gameB", std::nullopt, "json/bitfields/gameB.json", 0, 0, 3, {}});
    const auto index = builder.Build("cp2077_2_50");
    Require(index.entities.size() == 3, "wrong entity count");
    Require(index.entities[0].documentPath == "json/bitfields/gameB.json", "bitfield path is not exact");
    Require(index.entities[1].documentPath == "json/classes/gameA.json", "class path is not exact");
    Require(index.entities[2].documentPath == "json/enums/gameE.json", "enum path is not exact");
}

void TestFullPlanIsTextJsonCsharpNativeDbCppIndex()
{
    const auto plan = BuildWriterPlan(Profile::Full);
    const std::vector<std::string> expected = {"text", "json", "csharp", "nativedb-json", "cpp", "rtti-index"};
    std::vector<std::string> actual;
    for (const auto& entry : plan)
        actual.push_back(entry.id);
    Require(actual == expected, "full writer plan order is wrong");
}

void TestExplorerPlanIsJsonAndIndexOnly()
{
    const auto plan = BuildWriterPlan(Profile::Explorer);
    Require(plan.size() == 2 && plan[0].id == "json" && plan[1].id == "rtti-index",
            "explorer plan contains the wrong formats");
}

void TestPlanFormatIdsAreUniqueAndStable()
{
    for (const auto profile : {Profile::Full, Profile::Explorer})
    {
        const auto first = BuildWriterPlan(profile);
        const auto second = BuildWriterPlan(profile);
        Require(first == second, "writer plan is not stable");
        std::set<std::string> ids;
        for (const auto& entry : first)
            Require(ids.insert(entry.id).second, "writer plan contains a duplicate format id");
    }
}

void TestCheckedFileRejectsUnopenableAndFailedStream()
{
    TempDirectory temp;
    bool openRejected = false;
    try { (void)OpenOutputFile(temp.path / "missing" / "file.txt"); }
    catch (const std::exception&) { openRejected = true; }
    Require(openRejected, "unopenable output file was accepted");

    const auto path = temp.path / "failed.txt";
    auto file = OpenOutputFile(path);
    file << "partial";
    file.setstate(std::ios::badbit);
    bool completionRejected = false;
    try { CompleteOutputFile(file, path); }
    catch (const std::exception&) { completionRejected = true; }
    Require(completionRejected, "failed output stream was accepted as complete");
}

DumpExecutionResult SuccessfulFakeDump(const fs::path& aRunRoot, const Config&, const RuntimeTarget&)
{
    WriteUtf8(aRunRoot / "json" / "fixture.json", "{}\n");
    WriteUtf8(aRunRoot / "rtti-index.json", "{}\n");
    DumpExecutionResult result;
    result.counts.classes = 1;
    return result;
}

void TestRunnerFailureLeavesSessionNonAuthoritative()
{
    TempDirectory temp;
    Config config;
    config.profile = Profile::Explorer;
    DumpRunner runner(
        [](const fs::path& runRoot, const Config&, const RuntimeTarget&) -> DumpExecutionResult {
            WriteUtf8(runRoot / "json" / "partial.json", "partial");
            throw std::runtime_error("injected writer failure");
        },
        [] { return std::string("runner-failure"); },
        [] { return std::string("2026-10-29T12:00:00Z"); });
    bool rejected = false;
    try { (void)runner.Run(config, CurrentRuntimeTarget(), temp.path, {}); }
    catch (const std::exception&) { rejected = true; }
    Require(rejected, "runner swallowed injected failure");
    const auto incomplete = temp.path / "dumps" / "RTTIDumperAlternative" / "cp2077_2_50" /
                            "runner-failure.incomplete";
    Require(fs::exists(incomplete / "json" / "partial.json"), "runner removed partial evidence");
    Require(!fs::exists(incomplete / "dump-complete.json"), "failed runner wrote an authoritative marker");
}

void TestRunnerDoesNotMutateEarlierCompletedRun()
{
    TempDirectory temp;
    Config config;
    config.profile = Profile::Explorer;
    DumpRunner first(SuccessfulFakeDump, [] { return std::string("runner-success"); },
                     [] { return std::string("2026-10-29T12:00:00Z"); });
    const auto completed = first.Run(config, CurrentRuntimeTarget(), temp.path, {});
    Require(RunSession::IsCompleteRun(completed), "first fake run did not complete");

    DumpRunner second(
        [](const fs::path&, const Config&, const RuntimeTarget&) -> DumpExecutionResult {
            throw std::runtime_error("later failure");
        },
        [] { return std::string("runner-later-failure"); },
        [] { return std::string("2026-10-29T12:00:01Z"); });
    try { (void)second.Run(config, CurrentRuntimeTarget(), temp.path, {}); }
    catch (const std::exception&) {}
    Require(RunSession::IsCompleteRun(completed), "later failure mutated an earlier completed run");
}

void TestCheckedFilePreservesRepresentativeLegacyBytes()
{
    TempDirectory temp;
    const std::string fixture = "{\n  \"name\": \"gameExample\",\n  \"flags\": 0\n}\n";
    const auto path = temp.path / "legacy.json";
    auto file = OpenOutputFile(path);
    file << fixture;
    CompleteOutputFile(file, path);
    std::ifstream input(path, std::ios::binary);
    const std::string actual((std::istreambuf_iterator<char>(input)), std::istreambuf_iterator<char>());
    std::string expected;
    for (const char value : fixture)
        expected += value == '\n' ? "\r\n" : std::string(1, value);
    Require(actual == expected, "checked file changed representative legacy Windows bytes");
}

void TestWolvenKitWriterTreatsMissingPropertyOwnerAsNotDuplicate()
{
    TempDirectory temp;
    WolvenKitWriter writer(temp.path);
    Require(!writer.CheckForDuplicate(nullptr, nullptr), "property without an owner was treated as a duplicate");
}

void TestWolvenKitWriterDoesNotRequireOwnerForNameCollisionCheck()
{
    TempDirectory temp;
    WolvenKitWriter writer(temp.path);
    Require(!writer.HasOwnerNameCollision(nullptr, "Path"),
            "property without an owner was treated as colliding with its class name");
}

void TestManifestSchemaOneUsesExactRequiredFieldsAndFormatIds()
{
    const auto document = ToJson(SampleManifest());
    Require(document.size() == 8, "manifest root must contain exactly eight required fields");
    for (const auto* field : {"schemaVersion", "product", "target", "run", "schemas", "counts", "formats", "warnings"})
        Require(document.contains(field), std::string("manifest field missing: ") + field);
    const std::vector<std::string> expected = {"text", "json", "csharp", "nativedb-json", "cpp", "rtti-index"};
    std::vector<std::string> actual;
    for (const auto& format : document["formats"])
        actual.push_back(format["id"].get<std::string>());
    Require(actual == expected, "manifest format IDs/order are not canonical");
    Require(document["run"]["status"] == "complete", "complete manifest has wrong status");
}

void TestCompletionMarkerContainsOnlySchemaRunAndManifestVersion()
{
    const auto marker = ToJson(CompletionMarker{"run-1"});
    Require(marker.size() == 3, "completion marker must contain exactly three fields");
    Require(marker["schemaVersion"] == 1, "wrong marker schema");
    Require(marker["runId"] == "run-1", "wrong marker run ID");
    Require(marker["manifestSchemaVersion"] == 1, "wrong manifest schema link");
}

void TestIndexSchemaOneUsesRequiredEntityFieldsAndNullParent()
{
    IndexEntity entity{"class:gameExample", "class", "gameExample", std::nullopt,
                       "json/classes/gameExample.json", 1, 2, 0, {"CName"}};
    const auto index = ToJson(IndexDocument{CurrentRuntimeTarget().id, {entity}});
    Require(index["entityCount"] == 1, "wrong entity count");
    const auto& serialized = index["entities"][0];
    for (const auto* field : {"id", "kind", "name", "parent", "documentPath", "propertyCount",
                              "functionCount", "memberCount", "referencedTypes"})
        Require(serialized.contains(field), std::string("index entity field missing: ") + field);
    Require(serialized["parent"].is_null(), "absent parent must serialize as null");
    Require(serialized["memberCount"] == 0, "zero member count must remain present");
}

void TestJsonSerializationIsOrdinalAndStable()
{
    IndexDocument index{CurrentRuntimeTarget().id,
                        {{"enum:zeta", "enum", "zeta", std::nullopt, "json/enums/zeta.json", 0, 0, 1,
                          {"beta", "alpha", "alpha"}},
                         {"class:alpha", "class", "alpha", std::nullopt, "json/classes/alpha.json", 0, 0, 0, {}}}};
    const auto first = ToJson(index).dump();
    const auto second = ToJson(index).dump();
    Require(first == second, "serialization is not byte-stable");
    const auto parsed = nlohmann::json::parse(first);
    Require(parsed["entities"][0]["id"] == "class:alpha", "entities are not sorted ordinally");
    Require(parsed["entities"][1]["referencedTypes"] == nlohmann::json({"alpha", "beta"}),
            "references are not sorted and deduplicated");
}

void TestWarningAndStringBoundsRejectOversizedValues()
{
    auto manifest = SampleManifest();
    manifest.warnings.push_back({"TEST", std::string(257, 'x')});
    bool warningRejected = false;
    try { (void)ToJson(manifest); }
    catch (const ContractError&) { warningRejected = true; }
    Require(warningRejected, "oversized warning was accepted");

    IndexDocument index{CurrentRuntimeTarget().id,
                        {{"class:" + std::string(4097, 'x'), "class", "name", std::nullopt,
                          "json/classes/name.json", 0, 0, 0, {}}}};
    bool stringRejected = false;
    try { (void)ToJson(index); }
    catch (const ContractError&) { stringRejected = true; }
    Require(stringRejected, "oversized contract string was accepted");
}
} // namespace

int main(int aArgc, char** aArgv)
{
    const std::string filter = aArgc == 3 && std::string(aArgv[1]) == "--case" ? aArgv[2] : "";
    const std::vector<std::pair<std::string, std::function<void()>>> tests = {
        {"Config.MissingConfigUsesFullPrettyDefaults", TestMissingConfigUsesFullPrettyDefaults},
        {"Config.MissingPromptFieldDefaultsFalse", TestMissingPromptFieldDefaultsFalse},
        {"Config.PromptTrueAndFalseParse", TestPromptTrueAndFalseParse},
        {"Config.NonBooleanPromptFailsBeforeOutput", TestNonBooleanPromptFailsBeforeOutput},
        {"Config.AtomicSaveRoundTripsAllKnownFields", TestAtomicSaveRoundTripsAllKnownFields},
        {"Config.AtomicSaveFailurePreservesOriginal", TestAtomicSaveFailurePreservesOriginal},
        {"Config.FullAndExplorerProfilesParse", TestFullAndExplorerProfilesParse},
        {"Config.UnknownKeyAddsBoundedWarning", TestUnknownKeyAddsBoundedWarning},
        {"Config.InvalidJsonFailsBeforeOutput", TestInvalidJsonFailsBeforeOutput},
        {"Config.UnsupportedSchemaFailsBeforeOutput", TestUnsupportedSchemaFailsBeforeOutput},
        {"Config.UnknownProfileFailsBeforeOutput", TestUnknownProfileFailsBeforeOutput},
        {"Config.SchemaDocumentMatchesParserContract", TestSchemaDocumentMatchesParserContract},
        {"ProfileSelection.DisabledSkipsSelectorAndContinuesOnce", TestDisabledSkipsSelectorAndContinuesOnce},
        {"ProfileSelection.ExplorerPersistsThenContinues", TestExplorerPersistsThenContinues},
        {"ProfileSelection.FullPersistsThenContinues", TestFullPersistsThenContinues},
        {"ProfileSelection.CancelLeavesConfigAndDumpUntouched", TestCancelLeavesConfigAndDumpUntouched},
        {"ProfileSelection.SelectorFailureDoesNotContinue", TestSelectorFailureDoesNotContinue},
        {"ProfileSelection.PersistenceFailureDoesNotContinue", TestPersistenceFailureDoesNotContinue},
        {"ProfilePrompt.ExplorerAndFullMapToCorrectDefaultButtons", TestExplorerAndFullMapToCorrectDefaultButtons},
        {"ProfilePromptVisual.PaletteUsesApprovedDeepVioletValues", TestProfilePromptPaletteUsesApprovedDeepVioletValues},
        {"ProfilePromptVisual.LayoutAt96DpiMatchesDesign", TestProfilePromptLayoutAt96DpiMatchesDesign},
        {"ProfilePromptVisual.LayoutScalesAt144Dpi", TestProfilePromptLayoutScalesAt144Dpi},
        {"ProfilePromptVisual.CardsNeverOverlapAtSupportedDpi", TestProfilePromptCardsNeverOverlapAtSupportedDpi},
        {"ProfilePromptVisual.RoundRectDiameterPreservesDesignedRadius", TestProfilePromptRoundRectDiameterPreservesDesignedRadius},
        {"Config.GameRootResolvesOnlyExpectedBinX64ExecutableLayout", TestGameRootResolvesOnlyExpectedBinX64ExecutableLayout},
        {"Config.GameRootResolutionIgnoresCurrentWorkingDirectory", TestGameRootResolutionIgnoresCurrentWorkingDirectory},
        {"Contracts.ManifestSchemaOneUsesExactRequiredFieldsAndFormatIds", TestManifestSchemaOneUsesExactRequiredFieldsAndFormatIds},
        {"Contracts.CompletionMarkerContainsOnlySchemaRunAndManifestVersion", TestCompletionMarkerContainsOnlySchemaRunAndManifestVersion},
        {"Contracts.IndexSchemaOneUsesRequiredEntityFieldsAndNullParent", TestIndexSchemaOneUsesRequiredEntityFieldsAndNullParent},
        {"Contracts.JsonSerializationIsOrdinalAndStable", TestJsonSerializationIsOrdinalAndStable},
        {"Contracts.WarningAndStringBoundsRejectOversizedValues", TestWarningAndStringBoundsRejectOversizedValues},
        {"RunSession.CreateUsesTargetAndIncompleteSuffixWithoutOverwriting", TestCreateUsesTargetAndIncompleteSuffixWithoutOverwriting},
        {"RunSession.FinalizeWritesManifestRenamesThenWritesMarker", TestFinalizeWritesManifestRenamesThenWritesMarker},
        {"RunSession.IncompleteSuffixRejectsCompleteManifestAndMarker", TestIncompleteSuffixRejectsCompleteManifestAndMarker},
        {"RunSession.MissingMarkerRejectsRenamedDirectory", TestMissingMarkerRejectsRenamedDirectory},
        {"RunSession.MismatchedRunIdOrSchemaRejectsDirectory", TestMismatchedRunIdOrSchemaRejectsDirectory},
        {"RunSession.ExistingRunCollisionFailsWithoutMutation", TestExistingRunCollisionFailsWithoutMutation},
        {"RunSession.AbandonedSessionPreservesIncompleteEvidence", TestAbandonedSessionPreservesIncompleteEvidence},
        {"RunSession.PreviousCompletedRunSurvivesLaterFailure", TestPreviousCompletedRunSurvivesLaterFailure},
        {"IndexBuilder.IndexSortsEntitiesAndReferencesOrdinally", TestIndexSortsEntitiesAndReferencesOrdinally},
        {"IndexBuilder.IndexDeduplicatesRepeatedDirectReferences", TestIndexDeduplicatesRepeatedDirectReferences},
        {"IndexBuilder.IndexKeepsExactCaseInIdsButRejectsWindowsPathCollision", TestIndexKeepsExactCaseInIdsButRejectsWindowsPathCollision},
        {"IndexBuilder.IndexRejectsInvalidWindowsFilenameAndTraversalName", TestIndexRejectsInvalidWindowsFilenameAndTraversalName},
        {"IndexBuilder.IndexCountsDeclaredMembersOnly", TestIndexCountsDeclaredMembersOnly},
        {"IndexBuilder.IndexRepresentsClassEnumAndBitfieldWithExactDocumentPaths", TestIndexRepresentsClassEnumAndBitfieldWithExactDocumentPaths},
        {"Runner.FullPlanIsTextJsonCsharpNativeDbCppIndex", TestFullPlanIsTextJsonCsharpNativeDbCppIndex},
        {"Runner.ExplorerPlanIsJsonAndIndexOnly", TestExplorerPlanIsJsonAndIndexOnly},
        {"Runner.PlanFormatIdsAreUniqueAndStable", TestPlanFormatIdsAreUniqueAndStable},
        {"Runner.CheckedFileRejectsUnopenableAndFailedStream", TestCheckedFileRejectsUnopenableAndFailedStream},
        {"Runner.RunnerFailureLeavesSessionNonAuthoritative", TestRunnerFailureLeavesSessionNonAuthoritative},
        {"Runner.RunnerDoesNotMutateEarlierCompletedRun", TestRunnerDoesNotMutateEarlierCompletedRun},
        {"LegacyWriters.CheckedFilePreservesRepresentativeLegacyBytes", TestCheckedFilePreservesRepresentativeLegacyBytes},
        {"LegacyWriters.WolvenKitWriterTreatsMissingPropertyOwnerAsNotDuplicate", TestWolvenKitWriterTreatsMissingPropertyOwnerAsNotDuplicate},
        {"LegacyWriters.WolvenKitWriterDoesNotRequireOwnerForNameCollisionCheck", TestWolvenKitWriterDoesNotRequireOwnerForNameCollisionCheck},
    };

    int failures = 0;
    int executed = 0;
    for (const auto& [name, test] : tests)
    {
        if (!filter.empty() && name.rfind(filter + ".", 0) != 0)
            continue;
        ++executed;
        try
        {
            test();
            std::cout << "PASS: " << name << '\n';
        }
        catch (const std::exception& error)
        {
            ++failures;
            std::cerr << "FAIL: " << name << ": " << error.what() << '\n';
        }
    }
    if (executed == 0)
    {
        std::cerr << "FAIL: no tests matched\n";
        return 2;
    }
    std::cout << "SUMMARY: " << (executed - failures) << "/" << executed << " passed\n";
    return failures == 0 ? 0 : 1;
}
