#include "stdafx.hpp"
#include "ProfileSelection.hpp"

namespace RTTIAlternative
{
bool SelectProfileAndContinue(Config aConfig,
                              const std::filesystem::path& aConfigPath,
                              const ProfileChoiceSource& aChoose,
                              const DumpContinuation& aContinue)
{
    if (!aConfig.askProfileOnLaunch)
    {
        aContinue(aConfig);
        return true;
    }

    const auto choice = aChoose(aConfig.profile);
    if (choice == ProfileChoice::Cancelled)
        return false;

    aConfig.profile = choice == ProfileChoice::Explorer ? Profile::Explorer : Profile::Full;
    SaveConfigAtomic(aConfigPath, aConfig);
    aContinue(aConfig);
    return true;
}
} // namespace RTTIAlternative
