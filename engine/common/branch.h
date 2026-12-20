// MuseChat Volta | Modified 2026-12-20 | GPL-3.0. See engine/CHANGES.md.
#pragma once
#include "llama.h"
#include <cstdint>
#include <cstdlib>
#include <cstring>
#include <cstdio>
#include <algorithm>
// One sequence, one decode at a time, no state across generations. The llama and
// common DLLs use this POD through a single exported function.
struct MuseBranch {
    int mode,base,width;
    int parent[16],depth[16];
    int posCalls,maskCalls,buffers;
    void * cells[6];
    uint32_t * heads[6];
    bool active(int n,const llama_pos * p) const {
        return mode && p && n==width && p[0]==base;
    }
};
extern "C" LLAMA_API MuseBranch * muse_branch();
extern "C" LLAMA_API void muse_commit(int node);

