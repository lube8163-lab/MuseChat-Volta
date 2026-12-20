// MuseChat Volta | Modified 2026-12-20 | GPL-3.0. See engine/CHANGES.md.
#pragma once
#include "llama.h"
// Shared with llama-common only in this one-worker, one-sequence fork.
// Set from committed tokens, never from a speculative path or prompt text.
extern "C" LLAMA_API bool * muse_answer_phase();

extern "C" LLAMA_API bool * muse_general_head();
