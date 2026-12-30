#include "stdafx.hpp"
#include "RunSession.hpp"

#include <nlohmann/json.hpp>

#include <fstream>
#include <stdexcept>
#include <utility>

namespace RTTIAlternative
{
namespace
{
void ValidateComponent(const std::string& aValue, const char* aName)
{
    if (aValue.empty() || aValue.size() > 255 || aValue == "." || aValue == ".." ||
        aValue.find('/') != std::string::npos || aValue.find('\\') != std::string::npos)
    {
        throw std::invalid_argument(std::string(aName) + " is not a safe path component");
    }
}

void WriteJsonAtomically(const std::filesystem::path& aDestination, const nlohmann::ordered_json& aDocument)
{
    const auto temporary = std::filesystem::path(aDestination.wstring() + L".tmp");
    if (std::filesystem::exists(aDestination) || std::filesystem::exists(temporary))
        throw std::runtime_error("refusing to overwrite JSON output: " + aDestination.string());

    std::ofstream stream(temporary, std::ios::binary);
    if (!stream)
        throw std::runtime_error("unable to create temporary JSON output: " + temporary.string());
    stream << aDocument.dump();
    stream.flush();
    if (!stream)
        throw std::runtime_error("unable to flush temporary JSON output: " + temporary.string());
    stream.close();
    if (!stream)
        throw std::runtime_error("unable to close temporary JSON output: " + temporary.string());
    std::filesystem::rename(temporary, aDestination);
}

nlohmann::json ReadJson(const std::filesystem::path& aPath)
{
    std::ifstream stream(aPath, std::ios::binary);
    if (!stream)
        throw std::runtime_error("unable to read JSON contract");
    return nlohmann::json::parse(stream);
}
} // namespace

RunSession::RunSession(std::filesystem::path aWorkingDirectory, std::filesystem::path aFinalDirectory,
                       std::string aTargetId, std::string aRunId)
    : m_workingDirectory(std::move(aWorkingDirectory))
    , m_finalDirectory(std::move(aFinalDirectory))
    , m_targetId(std::move(aTargetId))
    , m_runId(std::move(aRunId))
{
}

RunSession RunSession::Create(const std::filesystem::path& aOutputRoot, std::string aTargetId, std::string aRunId)
{
    ValidateComponent(aTargetId, "target id");
    ValidateComponent(aRunId, "run id");
    if (aOutputRoot.empty())
        throw std::invalid_argument("output root is empty");

    const auto outputRoot = std::filesystem::absolute(aOutputRoot).lexically_normal();
    const auto targetRoot = outputRoot / aTargetId;
    const auto working = targetRoot / (aRunId + ".incomplete");
    const auto completed = targetRoot / aRunId;
    if (std::filesystem::exists(working) || std::filesystem::exists(completed))
        throw std::runtime_error("run path already exists");

    std::filesystem::create_directories(targetRoot);
    if (!std::filesystem::create_directory(working))
        throw std::runtime_error("unable to create unique incomplete run directory");
    return RunSession(working, completed, std::move(aTargetId), std::move(aRunId));
}

const std::filesystem::path& RunSession::WorkingDirectory() const noexcept
{
    return m_workingDirectory;
}

std::filesystem::path RunSession::Finalize(const ManifestDocument& aManifest)
{
    if (m_finalized)
        throw std::logic_error("run session is already finalized");
    if (aManifest.run.id != m_runId || aManifest.target.id != m_targetId)
        throw std::invalid_argument("manifest identity does not match the run session");

    const auto manifestJson = ToJson(aManifest);
    const auto markerJson = ToJson(CompletionMarker{m_runId});
    if (!std::filesystem::is_directory(m_workingDirectory))
        throw std::runtime_error("incomplete run directory is missing");
    if (std::filesystem::exists(m_finalDirectory))
        throw std::runtime_error("final run directory already exists");

    WriteJsonAtomically(m_workingDirectory / "dump-manifest.json", manifestJson);
    std::filesystem::rename(m_workingDirectory, m_finalDirectory);
    try
    {
        WriteJsonAtomically(m_finalDirectory / "dump-complete.json", markerJson);
    }
    catch (...)
    {
        try
        {
            if (!std::filesystem::exists(m_workingDirectory) && std::filesystem::is_directory(m_finalDirectory))
                std::filesystem::rename(m_finalDirectory, m_workingDirectory);
        }
        catch (...)
        {
        }
        throw;
    }
    m_finalized = true;
    return m_finalDirectory;
}

bool RunSession::IsCompleteRun(const std::filesystem::path& aRunRoot)
{
    try
    {
        if (!std::filesystem::is_directory(aRunRoot) || aRunRoot.filename().string().ends_with(".incomplete"))
            return false;
        const auto manifestPath = aRunRoot / "dump-manifest.json";
        const auto markerPath = aRunRoot / "dump-complete.json";
        if (!std::filesystem::is_regular_file(manifestPath) || !std::filesystem::is_regular_file(markerPath))
            return false;

        const auto manifest = ReadJson(manifestPath);
        const auto marker = ReadJson(markerPath);
        if (!manifest.is_object() || !marker.is_object() || marker.size() != 3)
            return false;
        if (manifest.value("schemaVersion", 0U) != ManifestSchemaVersion ||
            marker.value("schemaVersion", 0U) != CompletionMarkerSchemaVersion ||
            marker.value("manifestSchemaVersion", 0U) != ManifestSchemaVersion)
            return false;
        if (!manifest.contains("run") || !manifest["run"].is_object())
            return false;
        const auto runId = manifest["run"].value("id", std::string{});
        const auto status = manifest["run"].value("status", std::string{});
        const auto markerRunId = marker.value("runId", std::string{});
        return !runId.empty() && status == "complete" && markerRunId == runId &&
               aRunRoot.filename().string() == runId;
    }
    catch (...)
    {
        return false;
    }
}
} // namespace RTTIAlternative
