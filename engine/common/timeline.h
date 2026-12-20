// MuseChat Volta | Modified 2026-12-20 | GPL-3.0. See engine/CHANGES.md.
#pragma once
#include <chrono>
struct JaTimeline {
    int64_t start=0,candidates=0,first=0,end=0,last=0;
    static int64_t now(){return std::chrono::duration_cast<std::chrono::microseconds>(std::chrono::steady_clock::now().time_since_epoch()).count();}
    void begin(){last=end;start=now();candidates=first=end=0;}
    void done(int base){
        end=now();
        if(candidates && first && last && getenv("MUSE_DIAG"))
            fprintf(stderr,"MAG_TIME %d %lld %lld %lld %lld\n",base,(long long)(candidates-start),(long long)(first-candidates),(long long)(end-first),(long long)(start-last));
    }
};
inline JaTimeline & ja_timeline(){static thread_local JaTimeline stats;return stats;}
