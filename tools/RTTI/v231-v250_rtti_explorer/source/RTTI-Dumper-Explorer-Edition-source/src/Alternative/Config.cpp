#include "stdafx.hpp"
#include "Config.hpp"

#include <nlohmann/json.hpp>

#include <fstream>
#include <atomic>
#include <unordered_set>

namespace RTTIAlternative
{
namespace
{
constexpr std::uint32_t ConfigSchemaVersion = 1;
constexpr std::size_t MaximumWarningBytes = 256;

std::string BoundUtf8(std::string aMessage)
{
    if (aMessage.size() <= MaximumWarningBytes)
        return aMessage;

    aMessage.resize(MaximumWarningBytes);
    while (!aMessage.empty() && (static_cast<unsigned char>(aMessage.back()) & 0xC0) == 0x80)
        aMessage.pop_back();
    if (!aMessage.empty() && (static_cast<unsigned char>(aMessage.back()) & 0x80) != 0)
        aMessage.pop_back();
    return aMessage;
}

ConfigError Invalid(const std::string& aReason)
{
    return ConfigError("Invalid RTTI Dumper Alternative configuration: " + aReason);
}

std::string ProfileText(Profile aProfile)
{
    return aProfile == Profile::Explorer ? "explorer" : "full";
}

std::filesystem::path NewTemporarySibling(const std::filesystem::path& aPath)
{
    static std::atomic_uint64_t sequence{0};
    auto temporary = aPath;
    temporary += L".tmp-" + std::to_wstring(GetCurrentProcessId()) + L"-" +
                 std::to_wstring(GetTickCount64()) + L"-" + std::to_wstring(sequence.fetch_add(1));
    return temporary;
}
} // namespace

Config LoadConfig(const std::filesystem::path& aPath)
{
    Config config;
    std::error_code statusError;
    const bool exists = std::filesystem::exists(aPath, statusError);
    if (statusError)
        throw Invalid("unable to inspect the file");
    if (!exists)
        return config;
    if (!std::filesystem::is_regular_file(aPath, statusError) || statusError)
        throw Invalid("path is not a regular file");

    std::ifstream stream(aPath, std::ios::binary);
    if (!stream)
        throw Invalid("unable to open the file");

    nlohmann::json document;
    try
    {
        stream >> document;
    }
    catch (const nlohmann::json::exception& error)
    {
        throw Invalid(error.what());
    }
    if (!document.is_object())
        throw Invalid("root must be a JSON object");

    try
    {
        if (!document.contains("schemaVersion") || !document["schemaVersion"].is_number_unsigned())
            throw Invalid("schemaVersion must be the unsigned integer 1");
        config.schemaVersion = document["schemaVersion"].get<std::uint32_t>();
        if (config.schemaVersion != ConfigSchemaVersion)
            throw Invalid("unsupported schemaVersion");

        if (!document.contains("profile") || !document["profile"].is_string())
            throw Invalid("profile must be full or explorer");
        const auto profile = document["profile"].get<std::string>();
        if (profile == "full")
            config.profile = Profile::Full;
        else if (profile == "explorer")
            config.profile = Profile::Explorer;
        else
            throw Invalid("unknown profile");

        if (document.contains("askProfileOnLaunch"))
        {
            if (!document["askProfileOnLaunch"].is_boolean())
                throw Invalid("askProfileOnLaunch must be a boolean");
            config.askProfileOnLaunch = document["askProfileOnLaunch"].get<bool>();
        }

        if (!document.contains("prettyJson") || !document["prettyJson"].is_boolean())
            throw Invalid("prettyJson must be a boolean");
        config.prettyJson = document["prettyJson"].get<bool>();
    }
    catch (const nlohmann::json::exception& error)
    {
        throw Invalid(error.what());
    }

    static const std::unordered_set<std::string> knownKeys = {
        "schemaVersion", "profile", "askProfileOnLaunch", "prettyJson"};
    for (const auto& [key, value] : document.items())
    {
        (void)value;
        if (!knownKeys.contains(key))
            config.warnings.push_back({"CONFIG_UNKNOWN_KEY", BoundUtf8("Unknown configuration key: " + key)});
    }
    return config;
}

void SaveConfigAtomic(const std::filesystem::path& aPath, const Config& aConfig)
{
    nlohmann::ordered_json document;
    document["schemaVersion"] = aConfig.schemaVersion;
    document["profile"] = ProfileText(aConfig.profile);
    document["askProfileOnLaunch"] = aConfig.askProfileOnLaunch;
    document["prettyJson"] = aConfig.prettyJson;

    const auto temporary = NewTemporarySibling(aPath);
    try
    {
        std::ofstream stream(temporary, std::ios::binary | std::ios::trunc);
        if (!stream)
            throw Invalid("unable to create temporary file");
        stream << document.dump(2) << '\n';
        stream.flush();
        if (!stream)
            throw Invalid("unable to write temporary file");
        stream.close();
        if (!stream)
            throw Invalid("unable to close temporary file");

        if (!MoveFileExW(temporary.c_str(), aPath.c_str(), MOVEFILE_REPLACE_EXISTING | MOVEFILE_WRITE_THROUGH))
            throw Invalid("unable to replace the file (Windows error " + std::to_string(GetLastError()) + ")");
    }
    catch (...)
    {
        std::error_code cleanupError;
        std::filesystem::remove(temporary, cleanupError);
        throw;
    }
}
} // namespace RTTIAlternative
