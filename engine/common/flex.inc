// MuseChat Volta | Modified 2026-12-20 | GPL-3.0. See engine/CHANGES.md.
// Optional approximate mode for visible text only. Make the regular target
// sample first. Never replace a stop/control id, never accept a zero-probability
// token. If its branch was absent, allow a high-ranked substitute.
if(muse_dynamic_option("MUSE_FLEX") && *muse_answer_phase() && t.width==8 && draft_q[0].ids.size()==16){
    const auto raw=common_sampler_sparse_sample(prob.ids,prob.probs,common_sampler_dist_uniform,dist);
    const float hi=*std::max_element(prob.probs.begin(),prob.probs.end());
    int branch=-1;
    float best=-1.f;
    int count=0;
    for(int j=node+1;j<t.width;++j)if(t.parent[j]==node){
        ++count;
        auto x=draft[j-1];
        if(x==raw){branch=j;break;}
        if(x>=200000 || raw>=200000)continue;
        float px=common_sampler_sparse_get(prob.ids,prob.probs,x);
        if(px>best && px>=.12f*hi && px>=.035f){best=px;branch=j;}
    }
    const auto token=branch<0?raw:draft[branch-1];
    bool changed=token!=raw;
    if(changed && getenv("MUSE_DIAG"))fprintf(stderr,"FAST_SWAP %d %d %.5f %.5f\n",t.base,t.depth[node],hi,best);
    if(!node){
        if(branch!=1)miss=1;
        if(getenv("MUSE_DIAG")){
            const auto& ids=draft_q.front().ids;
            bool listed=std::find(ids.begin(),ids.end(),token)!=ids.end();
            fprintf(stderr,"MUSE_PICK %d %d %d %d\n",t.base,(int)listed,(int)(branch>=0),(int)(branch>=0));
        }
    }
    common_sampler_accept(gsmpl,token,true);result.push_back(token);
    if(branch<0)break;
    node=branch;
    continue;
}
