#pragma once

#include "Contracts.hpp"

#include <filesystem>
#include <string>

namespace RTTIAlternative
{
class RunSession
{
public:
    static RunSession Create(const std::filesystem::path& aOutputRoot, std::string aTargetId, std::string aRunId);

    const std::filesystem::path& WorkingDirectory() const noexcept;
    std::filesystem::path Finalize(const ManifestDocument& aManifest);

    static bool IsCompleteRun(const std::filesystem::path& aRunRoot);

private:
    RunSession(std::filesystem::path aWorkingDirectory, std::filesystem::path aFinalDirectory,
               std::string aTargetId, std::string aRunId);

    std::filesystem::path m_workingDirectory;
    std::filesystem::path m_finalDirectory;
    std::string m_targetId;
    std::string m_runId;
    bool m_finalized{false};
};
} // namespace RTTIAlternative
