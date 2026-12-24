#pragma once

#include <cstdint>
#include <string_view>

namespace rb1::diag {
void Start(bool native, double scale);
void Mark(const char* phase);
void Asset(const char* kind, std::string_view path);
enum class Op : uint8_t { BeginTiling, EndTiling, Present, Presented };
void Record(Op op, uint32_t arg) noexcept;
}  // namespace rb1::diag
