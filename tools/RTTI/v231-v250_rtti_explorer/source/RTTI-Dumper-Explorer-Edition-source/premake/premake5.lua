require("premake", ">=5.0.0-beta1")

newoption({ trigger = "runtime-target", value = "TARGET", description = "Exact Cyberpunk runtime target" })
newoption({ trigger = "red4ext-sdk-root", value = "PATH", description = "External RED4ext.SDK root" })
newoption({ trigger = "json-root", value = "PATH", description = "External nlohmann/json root" })
newoption({ trigger = "output-root", value = "PATH", description = "Isolated build output root" })

local targets = {
    cp2077_2_31 = {
        define = "RED4_RTTIDUMPER_RUNTIME_2_31",
        artifact = "RTTI.Dumper.Alternative-2.31",
        gameVersion = "2.31",
        red4extVersion = "1.30.0",
        sdkCommit = "ad7277714ad30d6885d7050c5ba24fa0102f6920"
    },
    cp2077_2_50 = {
        define = "RED4_RTTIDUMPER_RUNTIME_2_50",
        artifact = "RTTI.Dumper.Alternative-2.5",
        gameVersion = "2.5",
        red4extVersion = "1.31.0",
        sdkCommit = "5246e659d783e5834cc08a90e56c8932c9ed3449"
    }
}

local selectedTarget = targets[_OPTIONS["runtime-target"]]
if not selectedTarget then
    error("--runtime-target must be cp2077_2_31 or cp2077_2_50")
end
for _, required in ipairs({ "red4ext-sdk-root", "json-root", "output-root" }) do
    if not _OPTIONS[required] or _OPTIONS[required] == "" then
        error("--" .. required .. " is required")
    end
end

rttiArtifactBaseName = selectedTarget.artifact

paths = require("extensions/paths")

workspace("RED4.RTTIDumper")
    location("project")

    architecture("x86_64")
    configurations({ "Debug", "Release" })
    characterset("Unicode")
    symbols("Full")

    cppdialect("C++20")
    systemversion("latest")

    defines(
    {
        "WINVER=0x0601",
        "_WIN32_WINNT=0x0601",
        "WIN32_LEAN_AND_MEAN",
        "_CRT_SECURE_NO_WARNINGS",
        selectedTarget.define,
        'RTTI_ALTERNATIVE_GAME_VERSION="' .. selectedTarget.gameVersion .. '"',
        'RTTI_ALTERNATIVE_RED4EXT_VERSION="' .. selectedTarget.red4extVersion .. '"',
        'RTTI_ALTERNATIVE_SDK_COMMIT="' .. selectedTarget.sdkCommit .. '"',
        'RTTI_ALTERNATIVE_ARTIFACT_NAME="' .. selectedTarget.artifact .. '.dll"'
    })

    filter({ "configurations:Release" })
        optimize("On")

    filter({})

    include(paths.src())
    include(paths.tests())
