// MuseChat Volta | Modified 2026-12-20 | GPL-3.0. See engine/CHANGES.md.
// This path never runs with a sampler that relies on the draft distribution.
// The verifier still samples the full filtered target and uses the same bounds.
if(t.mode==2 && *muse_answer_phase() && muse_dynamic_option("MUSE_FLEX") && !getenv("MUSE_JA_TAPS") &&
   (!*muse_general_head() || (getenv("MUSE_PACE") && !strstr(getenv("MUSE_PACE"),"legacy"))) && getenv("MUSE_NEXT") && !strstr(getenv("MUSE_NEXT"),"core")){
#include "extended.inc"
#include "table.inc"
#include "lex.inc"
    const bool words=muse_reuse().direct && muse_dynamic_option("MUSE_FLOW") && strstr(muse_dynamic_option("MUSE_FLOW"),"lex");
    struct Vertex {
        int ids[16],extra=-1;
        bool terminal=false;
        int prev=0,offers=0,rank[16];
        float likelihood=1, q[16], utility[7];
        const float * row=nullptr;
    } nodes[8];
    auto score=[&](int j){
        auto & v=nodes[j];
        v.row=lattice+(size_t)(beg+t.depth[j]+1)*n_embd_dec;
        
#include "lexscore.inc"
        float mx=*std::max_element(s,s+16),total=0;
        for(int k=0;k<16;k++){
            total+=v.q[k]=std::exp(s[k]-mx);
            v.rank[k]=k;
        }
        std::sort(v.rank,v.rank+16,[s](int l,int r){return s[l]==s[r]?l<r:s[l]>s[r];});
        for(auto& f:v.q)f/=total;
        float left=1.f;
        for(int i=0;i<7;i++){
            float a=v.q[v.rank[i]];
            int bin=0;while(bin<18&&a>boundaries[bin])++bin;
            float x=gain[(j?2:0)+(i?1:0)][bin];
            v.utility[i]=std::min(x,left*.91f);
            if(i) v.utility[i]=std::min(v.utility[i],v.utility[i-1]);
            left-=v.utility[i];
        }
    };
    score(0);
    for(int j=1;j<8;++j){
        int p=0;float best=-1;
        for(int i=0;i<j;i++){
            auto &v=nodes[i];
            if(v.terminal)continue;
            float cur=v.likelihood*v.utility[v.offers];
            if(muse_reuse().direct && muse_dynamic_option("MUSE_FLOW") && !strstr(muse_dynamic_option("MUSE_FLOW"),"close")){
                if(v.offers==0 && j>1)cur*=strstr(muse_dynamic_option("MUSE_FLOW"),"reach")?1.46f:1.22f;
                if(v.offers>=2)cur*=.83f;
            }
            if(cur>best){best=cur;p=i;}
        }
        t.parent[j]=p;t.depth[j]=t.depth[p]+1;
        auto&v=nodes[p];
        int k=v.rank[v.offers++];
        nodes[j].terminal=v.extra==k;nodes[j].prev=k;nodes[j].likelihood=best;
        common_sampler_draft_q cand;
        cand.ids.resize(16);
        cand.q.resize(16);
        for(int i=0;i<16;i++){cand.ids[i]=(llama_token)v.ids[i];cand.q[i]=i==k?1.f:0.f;}
        result.push_back(cand.ids[k]);
        result_q.push_back(std::move(cand));
        if(j<7 && !nodes[j].terminal)score(j);
    }
    if(getenv("MUSE_DIAG"))fprintf(stderr,"MUSE_VALUE %d %d\n",t.base,nodes[0].offers);
    ja_timeline().candidates=JaTimeline::now();
    continue;
}
