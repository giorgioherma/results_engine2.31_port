#include "stdafx.hpp"
#include "CheckedFile.hpp"

#include <stdexcept>

std::fstream OpenOutputFile(const std::filesystem::path& aPath)
{
    std::fstream file(aPath, std::ios::out);
    if (!file.is_open() || !file)
        throw std::runtime_error("unable to open output file: " + aPath.string());
    return file;
}

void CompleteOutputFile(std::fstream& aFile, const std::filesystem::path& aPath)
{
    const bool writeSucceeded = static_cast<bool>(aFile);
    aFile.flush();
    const bool flushSucceeded = static_cast<bool>(aFile);
    aFile.close();
    const bool closeSucceeded = !aFile.is_open() && !aFile.fail();
    if (!writeSucceeded || !flushSucceeded || !closeSucceeded)
        throw std::runtime_error("output file did not complete successfully: " + aPath.string());
}
