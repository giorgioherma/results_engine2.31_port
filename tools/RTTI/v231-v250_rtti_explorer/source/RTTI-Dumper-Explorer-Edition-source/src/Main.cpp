#include "stdafx.hpp"

#include "Alternative/Config.hpp"
#include "Alternative/DumpRunner.hpp"
#include "Alternative/GamePaths.hpp"
#include "Alternative/ProfilePrompt.hpp"
#include "Alternative/ProfileSelection.hpp"
#include "Alternative/RuntimeTarget.hpp"

#include <atomic>

namespace
{
RED4ext::v1::PluginHandle g_pluginHandle{};
const RED4ext::v1::Sdk* g_sdk{};
std::atomic_bool g_runAttempted{false};

void LogError(std::string_view aMessage)
{
    if (g_sdk && g_sdk->logger && g_sdk->logger->ErrorF)
        g_sdk->logger->ErrorF(g_pluginHandle, "%.*s", static_cast<int>(aMessage.size()), aMessage.data());
}
} // namespace

RED4EXT_C_EXPORT bool RED4EXT_CALL Main(RED4ext::v1::PluginHandle aHandle, RED4ext::v1::EMainReason aReason,
                                        const RED4ext::v1::Sdk* aSdk)
{
    switch (aReason)
    {
    case RED4ext::v1::EMainReason::Load:
    {
        g_pluginHandle = aHandle;
        g_sdk = aSdk;
        g_runAttempted.store(false);
        RED4ext::v1::GameState state;
        state.OnEnter = nullptr;
        state.OnUpdate = [](RED4ext::CGameApplication* aApp) {
            (void)aApp;
            if (g_runAttempted.exchange(true))
                return true;
            try
            {
                const auto gameRoot = RTTIAlternative::ResolveCurrentGameRoot();
                const auto configPath = gameRoot / "red4ext" / "plugins" / "RTTIDumperAlternative.json";
                const auto config = RTTIAlternative::LoadConfig(configPath);
                RTTIAlternative::LogSink log;
                log.info = [](std::string_view message) {
                    if (g_sdk && g_sdk->logger && g_sdk->logger->InfoF)
                        g_sdk->logger->InfoF(g_pluginHandle, "%.*s", static_cast<int>(message.size()), message.data());
                };
                log.warn = [](std::string_view message) {
                    if (g_sdk && g_sdk->logger && g_sdk->logger->WarnF)
                        g_sdk->logger->WarnF(g_pluginHandle, "%.*s", static_cast<int>(message.size()), message.data());
                };
                log.error = LogError;
                const bool started = RTTIAlternative::SelectProfileAndContinue(
                    config,
                    configPath,
                    RTTIAlternative::PromptForProfile,
                    [&](const RTTIAlternative::Config& selectedConfig) {
                        RTTIAlternative::DumpRunner runner;
                        (void)runner.Run(selectedConfig, RTTIAlternative::CurrentRuntimeTarget(), gameRoot, log);
                    });
                if (!started && log.info)
                    log.info("RTTI Dumper Alternative dump cancelled before output creation");
            }
            catch (const std::exception& error)
            {
                LogError(error.what());
            }
            catch (...)
            {
                LogError("RTTI Dumper Alternative failed with an unknown exception");
            }

            return true;
        };
        state.OnExit = nullptr;

        aSdk->gameStates->Add(aHandle, RED4ext::EGameStateType::Running, &state);

        break;
    }
    case RED4ext::v1::EMainReason::Unload:
    {
        g_sdk = nullptr;
        break;
    }
    }

    return true;
}

RED4EXT_C_EXPORT void RED4EXT_CALL Query(RED4ext::v1::PluginInfo* aInfo)
{
    aInfo->name = L"RTTI Dumper Alternative";
    aInfo->author = L"DShadow";
    aInfo->version = RED4EXT_V1_SEMVER(1, 0, 0);
#if defined(RED4_RTTIDUMPER_RUNTIME_2_31)
    aInfo->runtime = RED4EXT_V1_RUNTIME_VERSION_2_31;
#elif defined(RED4_RTTIDUMPER_RUNTIME_2_50)
    aInfo->runtime = RED4EXT_V1_RUNTIME_VERSION_2_50;
#endif
    aInfo->sdk = RED4EXT_V1_SDK_VERSION_1_0_0_COMPAT_0_5_0;
}

RED4EXT_C_EXPORT uint32_t RED4EXT_CALL Supports()
{
    return RED4EXT_API_VERSION_1_COMPAT_0;
}
