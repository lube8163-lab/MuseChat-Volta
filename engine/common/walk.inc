// MuseChat Volta | Modified 2026-12-20 | GPL-3.0. See engine/CHANGES.md.
// One path per request. Tree rows are already produced by the target.
// The launch configuration uses only stateless target filters before dist.
// Never enter for thinking, repetition lookup, control tokens or strict sampling.
if (mode==2 && t.width==8 && muse_dynamic_option("MUSE_FLOW") && muse_reuse().direct && *muse_answer_phase() &&
    muse_dynamic_option("MUSE_FLEX") && !getenv("MUSE_JA_TAPS") && draft_q[0].ids.size()==16) {
    const char * recipe=muse_dynamic_option("MUSE_FLOW");
    auto &history=muse_reuse();
    const bool protect=strstr(recipe,"guard")||strstr(recipe,"safe");
    const bool safe=strstr(recipe,"safe")!=nullptr;
    const bool cautious=strstr(recipe,"close")!=nullptr;
    const bool wide=strstr(recipe,"wide")!=nullptr;
    const float ratio=cautious?.12f:wide?.05f:.083f;
    const float floor=cautious?.035f:wide?.008f:.018f;
    const float penalty=cautious?.32f:wide?.12f:.22f;
    const bool diag=getenv("MUSE_DIAG")!=nullptr;
    float u[8],best[8]={},cost[8]={},top[8]={},altp[8]={},ref[8]={};
    int next[8],raw[8];
    int length[8]={},path[8][8]={};
    if (protect) {
        const auto &v=history.v;
        const int n=(int)v.size();
        // Compute the repeated suffix including each hypothetical node, before choosing the path.
        for(int j=0;j<8;++j) {
            int r=t.depth[j];
            for(int q=j;q>0;q=t.parent[q])path[j][t.depth[q]-1]=draft[q-1];
            for(int a=n-1-(j==0);a>=std::max(0,n-384);--a){
                int b=0;
                for(;b<20 && b<=a;++b){
                    const int x=b<r ? path[j][r-1-b] : v[n-1+r-b];
                    if(v[a-b]!=x)break;
                }
                length[j]=std::max(b,length[j]);
                if(length[j]>=10)break;
            }
        }
        if(length[0]>=7)history.rest=std::max(t.base+12,history.rest);
    }
    // Coupled draws for nodes at the same depth. The raw choice at a
    // visited node still comes from that node's filtered target distribution.
    for (int i=0;i<8;i++)u[i]=common_sampler_dist_uniform(dist);
    for (int i=7;i>=0;--i) {
        auto a=common_sampler_sparse_p(gsmpl->chain,ctx,idxs[i],k);
        if(i==7)ja_timeline().first=JaTimeline::now();
        top[i]=*std::max_element(a.probs.begin(),a.probs.end());
        float rem=u[t.depth[i]];raw[i]=a.ids.back();
        for(size_t l=0;l<a.probs.size();++l){
            rem-=a.probs[l];
            if(rem<=0.f){raw[i]=a.ids[l];break;}
        }
        ref[i]=common_sampler_sparse_get(a.ids,a.probs,raw[i]);
        next[i]=-1;
        if(raw[i]<0 || raw[i]>=200000)continue;
        for(int j=i+1;j<8;++j)if(t.parent[j]==i){
            int x=draft[j-1];
            if(x<0 || x>=200000)continue;
            float px=common_sampler_sparse_get(a.ids,a.probs,x);
            if(!(px>0) || (raw[i]!=x && (px<floor || px<top[i]*ratio)))continue;
            const bool wary=protect && (t.base<history.rest || length[i]>=4 || length[j]>=5);
            if(raw[i]!=x && wary)continue;
            if(raw[i]!=x && safe && px<.020f && px<.30f*top[i])continue;
            float regret=raw[i]==x?0.f:std::log(top[i]/px);
            float reward=1.f+.93f*best[j]-(raw[i]==x?0.f:.18f+penalty*regret);
            if(protect){
                if(length[j]>=4)reward-=.48f;
                if(raw[i]!=x)reward-= (safe?.15f:.07f)*regret;
                if(raw[i]==x)reward+=safe?.47f:.18f;
            }
            if(reward>best[i]){
                next[i]=j;best[i]=reward;cost[i]=regret;altp[i]=px;
            }
        }
    }
    int substitutions=0;
    for(;;){
        int j=next[node];
        int pick=j<0?raw[node]:draft[j-1];
        if(pick!=raw[node]){
            ++substitutions;
            if(diag)fprintf(stderr,"FAST_SWAP %d %d %.6f %.6f\n",t.base,t.depth[node],top[node],altp[node]);
        }
        if(diag && !node){
            const auto &ids=draft_q[0].ids;
            bool included=std::find(ids.begin(),ids.end(),raw[0])!=ids.end();
            fprintf(stderr,"FLOW_HEAD %d %d %d %.6f %.6f\n",t.base,(int)included,j,top[0],ref[0]);
        }
        common_sampler_accept(gsmpl,pick,true);
        result.push_back(pick);
        if(j<0)break;
        node=j;
    }
    GGML_ASSERT((int)result.size()==t.depth[node]+1);
    if(diag)fprintf(stderr,"MUSE_BRANCH mode=%d base=%d advance=%d miss=%d alt=%d depth=%d row=%d checks=0 diff=0 buffers=%d masks=%d pos=%d\n",
        mode,t.base,(int)result.size(),result.size()==1,substitutions,t.depth[node],node,t.buffers,t.maskCalls,t.posCalls);
    if(protect && length[node]>=7)history.rest=std::max(history.rest,t.base+16);
    muse_reuse().commit(t.base,result);
    ja_taps().rows=nullptr;muse_commit(node);ja_timeline().done(t.base);
    return result;
}
