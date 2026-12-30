#pragma once

#include <filesystem>
#include <fstream>

std::fstream OpenOutputFile(const std::filesystem::path& aPath);
void CompleteOutputFile(std::fstream& aFile, const std::filesystem::path& aPath);
