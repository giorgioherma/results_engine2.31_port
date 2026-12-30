#include "stdafx.hpp"
#include "DumpRunner.hpp"

#include "RunSession.hpp"
#include "WriterPlan.hpp"

#if !defined(RTTI_ALTERNATIVE_CONTRACT_TESTS)
#include "../Dumper.hpp"
#include "../SuspendThreads.hpp"
#include "../Writers/JsonWriter.hpp"
#include "../Writers/NativeDBJsonWriter.hpp"
#include "../Writers/TextWriter.hpp"
#include "../Writers/WolvenKitWriter.hpp"

#include <RED4ext/Dump/Reflection.hpp>
#include <Windows.h>
#endif

#include <algorithm>
#include <atomic>
#include <chrono>
#include <cctype>
#include <ctime>
#include <iomanip>
#include <set>
#include <sstream>
#include <stdexcept>

namespace RTTIAlternative
{
namespace
{
std::string Bounded(std::string aMessage)
{
    constexpr std::size_t MaximumLogBytes = 512;
    if (aMessage.size() > MaximumLogBytes)
        aMessage.resize(MaximumLogBytes);
    return aMessage;
}

void Log(const std::function<void(std::string_view)>& aSink, const std::string& aMessage)
{
    if (aSink)
        aSink(Bounded(aMessage));
}

std::vector<FormatRecord> CollectFormats(const std::filesystem::path& aRunRoot,
                                         const std::vector<WriterPlanEntry>& aPlan)
{
    std::vector<FormatRecord> formats;
    for (const auto& entry : aPlan)
    {
        const auto root = aRunRoot / entry.relativeRoot;
        std::uint64_t fileCount = 0;
        std::uint64_t totalBytes = 0;
        if (std::filesystem::is_regular_file(root))
        {
            fileCount = 1;
            totalBytes = std::filesystem::file_size(root);
        }
        else if (std::filesystem::is_directory(root))
        {
            for (const auto& item : std::filesystem::recursive_directory_iterator(root))
            {
                if (!item.is_regular_file())
                    continue;
                ++fileCount;
                totalBytes += item.file_size();
            }
        }
        else
        {
            throw std::runtime_error("required format output is missing: " + entry.id);
        }
        if (fileCount == 0)
            throw std::runtime_error("required format output is empty: " + entry.id);
        formats.push_back({entry.id, "complete", fileCount, totalBytes});
    }
    return formats;
}

std::string ProfileText(Profile aProfile)
{
    return aProfile == Profile::Explorer ? "explorer" : "full";
}

#if !defined(RTTI_ALTERNATIVE_CONTRACT_TESTS)
std::string UtcNow()
{
    const auto now = std::chrono::system_clock::now();
    const std::time_t time = std::chrono::system_clock::to_time_t(now);
    std::tm utc{};
    gmtime_s(&utc, &time);
    std::ostringstream stream;
    stream << std::put_time(&utc, "%Y-%m-%dT%H:%M:%SZ");
    return stream.str();
}

std::string NewRunId()
{
    static std::atomic_uint64_t sequence{0};
    auto timestamp = UtcNow();
    timestamp.erase(std::remove_if(timestamp.begin(), timestamp.end(), [](unsigned char value) {
                        return !std::isalnum(value);
                    }),
                    timestamp.end());
    std::ostringstream stream;
    stream << timestamp << '-' << std::hex << GetCurrentProcessId() << '-' << sequence.fetch_add(1);
    return stream.str();
}

DumpExecutionResult ExecuteNativeDump(const std::filesystem::path& aRunRoot, const Config& aConfig,
                                      const RuntimeTarget& aTarget)
{
    SuspendThreads suspendedThreads;
    Dumper dumper;
    DumpExecutionResult result;
    for (const auto& entry : BuildWriterPlan(aConfig.profile))
    {
        if (entry.id == "text")
            dumper.Run(std::make_shared<TextWriter>(aRunRoot));
        else if (entry.id == "json")
            dumper.Run(std::make_shared<JsonWriter>(aRunRoot, aConfig.prettyJson));
        else if (entry.id == "csharp")
            dumper.Run(std::make_shared<WolvenKitWriter>(aRunRoot));
        else if (entry.id == "nativedb-json")
            dumper.Run(std::make_shared<NativeDBJsonWriter>(aRunRoot));
        else if (entry.id == "cpp")
            RED4ext::GameReflection::Dump(aRunRoot / "cpp");
        else if (entry.id == "rtti-index")
        {
            auto writer = std::make_shared<IndexWriter>(aRunRoot, std::string(aTarget.id), aConfig.prettyJson);
            dumper.Run(writer);
            result.counts = writer->Counts();
        }
        else
            throw std::logic_error("writer plan contains an unsupported format");
    }
    return result;
}
#endif
} // namespace

#if !defined(RTTI_ALTERNATIVE_CONTRACT_TESTS)
DumpRunner::DumpRunner()
    : DumpRunner(ExecuteNativeDump, NewRunId, UtcNow)
{
}
#endif

DumpRunner::DumpRunner(DumpWork aWork, RunIdSource aRunIdSource, UtcNowSource aUtcNowSource)
    : m_work(std::move(aWork))
    , m_runIdSource(std::move(aRunIdSource))
    , m_utcNowSource(std::move(aUtcNowSource))
{
    if (!m_work || !m_runIdSource || !m_utcNowSource)
        throw std::invalid_argument("DumpRunner dependencies must be callable");
}

std::filesystem::path DumpRunner::Run(const Config& aConfig, const RuntimeTarget& aTarget,
                                      const std::filesystem::path& aGameRoot, const LogSink& aLog)
{
    const auto outputRoot = std::filesystem::absolute(aGameRoot / "dumps" / "RTTIDumperAlternative").lexically_normal();
    const auto runId = m_runIdSource();
    auto session = RunSession::Create(outputRoot, std::string(aTarget.id), runId);
    for (const auto& warning : aConfig.warnings)
        Log(aLog.warn, warning.code + ": " + warning.message);
    Log(aLog.info, "Starting RTTI dump " + runId + " (" + ProfileText(aConfig.profile) + ")");

    const auto startedUtc = m_utcNowSource();
    const auto started = std::chrono::steady_clock::now();
    try
    {
        auto execution = m_work(session.WorkingDirectory(), aConfig, aTarget);
        execution.formats = CollectFormats(session.WorkingDirectory(), BuildWriterPlan(aConfig.profile));
        const auto completedUtc = m_utcNowSource();
        const auto duration = std::chrono::duration_cast<std::chrono::milliseconds>(std::chrono::steady_clock::now() - started);
        ManifestDocument manifest;
        manifest.target = aTarget;
        manifest.run = {runId, startedUtc, completedUtc, static_cast<std::uint64_t>(duration.count()),
                        aConfig.profile, aConfig.prettyJson};
        manifest.counts = execution.counts;
        manifest.formats = std::move(execution.formats);
        manifest.warnings = aConfig.warnings;
        const auto completed = session.Finalize(manifest);
        Log(aLog.info, "Completed RTTI dump " + runId);
        return completed;
    }
    catch (const std::exception& error)
    {
        Log(aLog.error, "RTTI dump failed: " + std::string(error.what()));
        throw;
    }
}
} // namespace RTTIAlternative
