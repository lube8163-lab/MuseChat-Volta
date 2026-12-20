// MuseChat Volta | Modified 2026-12-20 | GPL-3.0. See engine/CHANGES.md.
if(is_dflash2 && n_seq==1 && selector_top_k==16 && dp.n_max>=7 && (params.n_max==7 || (params.n_max==15 && option_muse("span"))) &&
   !is_dspark && dp.use_rejection && dp.temp>0 && getenv("MUSE_TREE") && option_muse("copy")){
    auto & hist=muse_reuse();
    hist.anchor(dp.pos0,dp.id_last);
    const bool active=!option_muse("phase") || *muse_answer_phase();
    const int wide=active && option_muse("span") && dp.n_max>=15 ? hist.search(10,15) : -1;
    const int at=!active ? -1 : wide>=0 ? wide : hist.search(8);
// A verbatim passage may come from a previous user or assistant turn.
// Accept only through the normal verified path, never forward control tokens.
    int reuse_prompt=-1,words=0;
    if(active && at<0 && dp.prompt && dp.prompt->size()>18 && hist.v.size()>=6 &&
        getenv("MUSE_NEXT") && !strstr(getenv("MUSE_NEXT"),"core")){
        const auto & src=*dp.prompt;
        int best=5,lim=std::min((int)src.size(),dp.pos0-(int)hist.v.size()+1);
        for(int i=lim-7;i>=6;--i){
            if(src[i-1]!=hist.v.back())continue;
            int j=0;
            while(j<i && j<40 && j<(int)hist.v.size() && src[i-1-j]>=0 && src[i-1-j]<200000 &&
                  src[i-1-j]==hist.v[hist.v.size()-1-j])++j;
            if(j<=best)continue;
            int n=0;
            while(n<15 && i+n<lim && src[i+n]>=0 && src[i+n]<200000)++n;
            if(n<7)continue;
            best=j;reuse_prompt=i;words=(n>=15 && j>=10 && dp.n_max>=15)?15:7;
            if(j>=28)break;
        }
    }

    if(at>=0 && hist.direct && !*muse_general_head() && muse_dynamic_option("MUSE_FLEX") &&
       muse_dynamic_option("MUSE_FLOW") && strstr(muse_dynamic_option("MUSE_FLOW"),"fresh")){
        int matched=0,n=(int)hist.v.size();
        while(matched<at && matched<64 && hist.v[at-1-matched]==hist.v[n-1-matched]) ++matched;
        hist.copied=dp.pos0;hist.match=matched;
        if(matched>=10) {
            hist.rest=std::max(hist.rest,dp.pos0+40);
            if(getenv("MUSE_DIAG"))fprintf(stderr,"FLOW_COOL %d %d\n",dp.pos0,matched);
        }
    }
    if(at>=0 || reuse_prompt>=0){
        auto & t=*muse_branch();
        auto & result=*dp.result;
        auto & result_q=*dp.result_q_dflash;
        GGML_ASSERT(!t.mode && result.empty() && result_q.empty());
        t={};t.mode=2;t.base=dp.pos0;t.width=reuse_prompt>=0?words+1:(wide>=0?16:8);t.parent[0]=-1;
        for(int j=1;j<t.width;++j) {
            t.parent[j]=j-1;t.depth[j]=j;
            common_sampler_draft_q point;
            point.ids={reuse_prompt>=0?(*dp.prompt)[reuse_prompt+j-1]:hist.v[at+j-1]};point.q={1.0f};
            result.push_back(point.ids[0]);result_q.push_back(std::move(point));
        }
        fprintf(stderr,"MUSE_COPY %d %d\n",t.base,t.width-1);
        if(reuse_prompt>=0 && getenv("MUSE_DIAG"))fprintf(stderr,"MUSE_INPUT_COPY %d %d\n",t.base,words);
        // Keep normal target verification, KV feature injection, commit, rejection and fallback.
        continue;
    }
}
