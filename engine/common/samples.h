// MuseChat Volta | Modified 2026-12-20 | GPL-3.0. See engine/CHANGES.md.
#pragma once
#include <vector>
#include <cstdio>
#include <cstdlib>
#include <algorithm>
#include <cstdint>
#include <cstring>
// The seven padding areas and unused anchor row carry final normalized draft
// activations in capture mode only, with no extra target forward passes.
struct JATaps {
    int32_t id=0,base=-1,anchor=0;
    const float * rows=nullptr;
    int which[8]={};
    FILE * stream=nullptr;
    void begin(){++id;base=-1;rows=nullptr;}
    void record(int pos,int depth,int prev,const std::vector<llama_token>& ids,const std::vector<float>& p){
        if(!rows || base!=pos || depth>=7 || prev<0 || prev>=16)return;
        if(!stream){stream=_wfopen(_wgetenv(L"MUSE_JA_TAPS"),L"wb");GGML_ASSERT(stream);}
        constexpr int W=6656,N=16,H=272;
        const float * r=rows+(depth+1)*W;
        int32_t ns=std::min((int)ids.size(),64);
        int32_t hdr[]={0x4a413231,id,pos,depth,prev,anchor,ns};
        auto send=[&](const void* v,int n){GGML_ASSERT(fwrite(v,4,n,stream)==n);};
        send(hdr,7);send(ids.data(),ns);send(p.data(),ns);
        send(r,16);send(r+16+prev*16,16);
        send(rows+depth*H,H);send(r+H,W-H);
        GGML_ASSERT(fflush(stream)==0);
    }
};
inline JATaps & ja_taps(){static thread_local JATaps value;return value;}
