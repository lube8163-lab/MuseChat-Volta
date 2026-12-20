// MuseChat Volta | Modified 2026-12-20 | GPL-3.0. See engine/CHANGES.md.
// Protect natural-language answers in fast Off only. Copying from the prompt,
// code routing, ordinary rejection, and hidden reasoning keep their old policies.
if(mode==2 && muse_reuse().direct && !*muse_general_head() && muse_dynamic_option("MUSE_FLEX") &&
   muse_dynamic_option("MUSE_FLOW") && strstr(muse_dynamic_option("MUSE_FLOW"),"fresh") && draft_q.front().ids.size()==1 &&
   muse_reuse().copied==t.base && node+1<t.width && prob.ids.size()>1) {
    const int x=draft[node];
    const float p=common_sampler_sparse_get(prob.ids,prob.probs,x);
    // Break a second long self-copy only at a genuine fork in the filtered distribution.
    if(x>=0 && x<200000 && p>.0f && p<=.93f && muse_reuse().match+node>=13) {
        const auto next=std::max_element(prob.probs.begin(),prob.probs.end())-prob.probs.begin();
        if(prob.ids[next]<200000 && std::all_of(prob.ids.begin(),prob.ids.end(),[](int id){return id>=0 && id<200000;})) {
            float sum=0;
            for(size_t l=0;l<prob.ids.size();++l){
                if(prob.ids[l]==x)prob.probs[l]=0;
                sum+=prob.probs[l];
            }
            GGML_ASSERT(sum>0);
            for(float& f:prob.probs)f/=sum;
            if(getenv("MUSE_DIAG"))fprintf(stderr,"FLOW_ESCAPE %d %d %.4f\n",t.base,node,p);
        }
    }
}
