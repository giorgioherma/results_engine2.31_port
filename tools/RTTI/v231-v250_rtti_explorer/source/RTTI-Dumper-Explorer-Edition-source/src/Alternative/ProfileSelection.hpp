#pragma once

#include "Config.hpp"

#include <filesystem>
#include <functional>

namespace RTTIAlternative
{
enum class ProfileChoice
{
    Explorer,
    Full,
    Cancelled
};

using ProfileChoiceSource = std::function<ProfileChoice(Profile)>;
using DumpContinuation = std::function<void(const Config&)>;

bool SelectProfileAndContinue(Config aConfig,
                              const std::filesystem::path& aConfigPath,
                              const ProfileChoiceSource& aChoose,
                              const DumpContinuation& aContinue);
} // namespace RTTIAlternative
