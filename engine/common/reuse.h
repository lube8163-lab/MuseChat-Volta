// MuseChat Volta | Modified 2026-12-20 | GPL-3.0. See engine/CHANGES.md.
#pragma once
#include <vector>
#include <cstring>
#include <cstdlib>
#include "phase.h"
inline bool option_muse(const char * flag){
    const char * s=getenv("MUSE_STRATEGY");
    if(!s || !strstr(s,flag))return false;
    if(strstr(s,"phase") && !*muse_answer_phase() &&
        (!strcmp(flag,"sharp") || !strcmp(flag,"policy")))return false;
    return true;
}
// One llama-common session per worker. Never carry a speculative suffix between prompts.
struct MuseReuse {
    std::vector<llama_token> v;
    int next=-1,direct_at=-1;
    bool seen_eom=false,direct=false;int rest=-1,copied=-1,match=0;
    void reset(){direct=false;rest=-1;copied=-1;match=0;std::fill(v.begin(),v.end(),0);v.clear();next=-1;direct_at=-1;seen_eom=false;*muse_answer_phase()=false;*muse_general_head()=false;}
    void observe(llama_token token,int pos) {
        // IDs confirmed from Muse Glimmer 1.5 Q4_K tokenizer and the official chat template.
        if(token==200007)seen_eom=true; // <|eom|> ends assistant to=self
        if(token==200023 && seen_eom && !*muse_answer_phase() && option_muse("phase")){
            *muse_answer_phase()=true; // <|message|> after the recipient header
            if(getenv("MUSE_DIAG"))fprintf(stderr,"MUSE_BODY_START %d\n",pos+1);
        }
    }
    void anchor(int base,llama_token id){
        if(next!=base || v.empty() || v.back()!=id){const bool direct=v.empty() && base>=0 && direct_at==base;
            reset();v.push_back(id);observe(id,base);
            if(direct){this->direct=true;
                *muse_answer_phase()=true;
                if(getenv("MUSE_DIAG"))fprintf(stderr,"PACE_DIRECT %d\nMUSE_BODY_START %d\n",base,base);
            }}
    }
    void commit(int base,const std::vector<llama_token> & out){
        int pos=base;
        for(auto id:out)observe(id,++pos);
        v.insert(v.end(),out.begin(),out.end());next=base+(int)out.size();
    }
    int search(int required,int advance=7) const {
        const int n=(int)v.size();
        int best=required-1,where=-1;
        for(int i=n-advance;i>=required;--i){
            if(v[i-1]!=v[n-1])continue;
            int z=1;
            while(z<i && z<48 && v[i-1-z]==v[n-1-z])++z;
            if(z>best){where=i;best=z;if(z>=32)break;}
        }
        return where;
    }
};
inline MuseReuse & muse_reuse(){static thread_local MuseReuse instance;return instance;}
