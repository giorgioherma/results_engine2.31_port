#pragma once

#include "Config.hpp"
#include "Contracts.hpp"
#include "IndexWriter.hpp"
#include "RuntimeTarget.hpp"

#include <filesystem>
#include <functional>
#include <string>
#include <string_view>

namespace RTTIAlternative
{
struct LogSink
{
    std::function<void(std::string_view)> info;
    std::function<void(std::string_view)> warn;
    std::function<void(std::string_view)> error;
};

struct DumpExecutionResult
{
    DumpCounts counts;
    std::vector<FormatRecord> formats;
};

using DumpWork = std::function<DumpExecutionResult(const std::filesystem::path&, const Config&, const RuntimeTarget&)>;
using RunIdSource = std::function<std::string()>;
using UtcNowSource = std::function<std::string()>;

class DumpRunner
{
public:
    DumpRunner();
    DumpRunner(DumpWork aWork, RunIdSource aRunIdSource, UtcNowSource aUtcNowSource);

    std::filesystem::path Run(const Config& aConfig, const RuntimeTarget& aTarget,
                              const std::filesystem::path& aGameRoot, const LogSink& aLog);

private:
    DumpWork m_work;
    RunIdSource m_runIdSource;
    UtcNowSource m_utcNowSource;
};
} // namespace RTTIAlternative
