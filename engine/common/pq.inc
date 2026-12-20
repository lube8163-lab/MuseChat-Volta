// MuseChat Volta | Modified 2026-12-20 | GPL-3.0. See engine/CHANGES.md.
// Per-visited-node distributions only, with no token IDs or decoded strings.
if (getenv("MUSE_DIAG")) {
    int first=0, nc=0;
    for (int j=node+1;j<t.width;++j)if(t.parent[j]==node){++nc;if(!first)first=j;}
    if (first) {
        auto & cand=draft_q[first-1];
        const auto & q=cand.q;
        auto & a=prob.probs;
        auto imax=std::max_element(a.begin(),a.end())-a.begin();
        auto jmax=std::max_element(q.begin(),q.end())-q.begin();
        float support=0,cover=0;
        for(auto id:cand.ids)support+=common_sampler_sparse_get(prob.ids,a,id);
        for(int j=node+1;j<t.width;++j)if(t.parent[j]==node)
            cover+=common_sampler_sparse_get(prob.ids,a,draft[j-1]);
        char buf[500]={};
        int off=snprintf(buf,sizeof buf,"MUSE_PQ %d %d %d %.5f %.5f %d %.5f %.5f",t.base,t.depth[node],nc,
                a[imax],q[jmax],int(prob.ids[imax]==cand.ids[jmax]),support,cover);
        for(float pow : {.25f,.5f,.75f,1.f,1.3f,1.7f,2.5f,4.f}) {
            float mass=0,sum=0;
            for(auto w:q)sum+=std::pow(w,pow);
            for(size_t i=0;i<q.size();++i)mass+=std::min(std::pow(q[i],pow)/sum,common_sampler_sparse_get(prob.ids,a,cand.ids[i]));
            off+=snprintf(buf+off,sizeof buf-off," %.5f",mass);
        }
        fprintf(stderr,"%s\n",buf);
    }
}
