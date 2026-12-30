#pragma once

#include <cstdint>
#include <filesystem>
#include <stdexcept>
#include <string>
#include <vector>

namespace RTTIAlternative
{
enum class Profile
{
    Full,
    Explorer
};

struct Warning
{
    std::string code;
    std::string message;
};

struct Config
{
    std::uint32_t schemaVersion{1};
    Profile profile{Profile::Full};
    bool askProfileOnLaunch{false};
    bool prettyJson{true};
    std::vector<Warning> warnings;
};

class ConfigError : public std::runtime_error
{
public:
    using std::runtime_error::runtime_error;
};

Config LoadConfig(const std::filesystem::path& aPath);
void SaveConfigAtomic(const std::filesystem::path& aPath, const Config& aConfig);
} // namespace RTTIAlternative
