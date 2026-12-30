#pragma once

#include "Contracts.hpp"

#include <string>
#include <vector>

namespace RTTIAlternative
{
class IndexBuilder
{
public:
    void Add(IndexEntity aEntity);
    IndexDocument Build(std::string aTargetId) const;

private:
    std::vector<IndexEntity> m_entities;
};
} // namespace RTTIAlternative
