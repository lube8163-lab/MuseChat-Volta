// MuseChat Volta | Modified 2026-12-20 | GPL-3.0. See engine/CHANGES.md.
// Visit only the rows required by the sampled path. Each failed child leaves
// the normalized positive part of p-q for the next independent proposal.
auto & t=*muse_branch();
const int mode=t.mode;
GGML_ASSERT(idxs.size()==t.width && draft.size()+1==t.width && (t.width==8 || t.width==16));
const int n=llama_sampler_chain_n(gsmpl->chain);
auto * dist=llama_sampler_chain_get(gsmpl->chain,n-1);
std::vector<llama_token> result;
int node=0,alt=0,checks=0,miss=0;
float err=0;
#include "walk.inc"
for(;;) {
    llama_token omit=-1;
    if(muse_reuse().direct && !*muse_general_head() && muse_dynamic_option("MUSE_FLEX") &&
       muse_dynamic_option("MUSE_FLOW") && strstr(muse_dynamic_option("MUSE_FLOW"),"cycle")){
        const auto &a=muse_reuse().v;
        const int end=(int)(a.size()+result.size());
        auto get=[&](int i){return i<(int)a.size()?a[i]:result[i-a.size()];};
        for(int step=1;step<=4;step++){
            int limit=step==1?10:step*7;
            if(end<limit || get(end-1)!=get(end-1-step))continue;
            bool same=true;
            for(int i=2;i<=limit-step;i++)
                if(get(end-i)!=get(end-i-step)){same=false;break;}
            if(!same)continue;
            int id=get(end-step);
            if(id>=0 && id<200000){
                const auto piece=common_token_to_piece(ctx,id);
                if(piece.find_first_not_of(" \n\t\r")==std::string::npos)continue;
                omit=id;break;
            }
        }
    }
    auto prob=common_sampler_sparse_p(gsmpl->chain,ctx,idxs[node],k,omit);
#include "repeat.inc"
    if(getenv("MUSE_JA_TAPS") && *muse_answer_phase() && t.width==8 && ja_taps().base==t.base)
        ja_taps().record(t.base,t.depth[node],ja_taps().which[node],prob.ids,prob.probs);
if(!node)ja_timeline().first=JaTimeline::now();
#include "pq.inc"
    if(mode>=8 && node>=1 && node<=3){
        auto twin=common_sampler_sparse_p(gsmpl->chain,ctx,idxs[node+4],k);
        for(size_t i=0;i<prob.ids.size();++i)err=std::max(err,std::abs(prob.probs[i]-common_sampler_sparse_get(twin.ids,twin.probs,prob.ids[i])));
        for(size_t i=0;i<twin.ids.size();++i)err=std::max(err,std::abs(twin.probs[i]-common_sampler_sparse_get(prob.ids,prob.probs,twin.ids[i])));
        ++checks;
    }
#include "flex.inc"
    int next=-1,rank=0;
    for(int j=node+1;j<(mode>=8?5:t.width);++j) {
        if(t.parent[j]!=node)continue;
        auto x=draft[j-1];
        auto & q=draft_q[j-1];
        float px=common_sampler_sparse_get(prob.ids,prob.probs,x);
        float qx=common_sampler_sparse_get(q.ids,q.q,x);
        GGML_ASSERT(qx>0.0f);
        if(common_sampler_dist_uniform(dist)<std::min(1.0f,px/qx)){
            next=j;alt+=rank>0;break;
        }
        ++rank;
        float sum=0;
        for(size_t m=0;m<prob.ids.size();++m){
            prob.probs[m]=std::max(0.0f,prob.probs[m]-common_sampler_sparse_get(q.ids,q.q,prob.ids[m]));
            sum+=prob.probs[m];
        }
        GGML_ASSERT(sum>0);
        for(float & f:prob.probs)f/=sum;
    }
    if(node==0 && rank)miss=1;
    llama_token token=next<0?common_sampler_sparse_sample(prob.ids,prob.probs,common_sampler_dist_uniform,dist):draft[next-1];
    if(node==0 && getenv("MUSE_DIAG")){
        const auto & ids=draft_q.front().ids;
        bool contained=std::find(ids.begin(),ids.end(),token)!=ids.end();
        bool proposed=false;
        for(int j=1;j<t.width;++j)if(t.parent[j]==0 && draft[j-1]==token)proposed=true;
        fprintf(stderr,"MUSE_PICK %d %d %d %d\n",t.base,(int)contained,(int)proposed,(int)(next>=0));
    }
    common_sampler_accept(gsmpl,token,true);result.push_back(token);
    if(next<0)break;
    node=next;
}
if(mode==9 && node>=1 && node<=3)node+=4;
GGML_ASSERT((int)result.size()==t.depth[node]+1);
fprintf(stderr,"MUSE_BRANCH mode=%d base=%d advance=%d miss=%d alt=%d depth=%d row=%d checks=%d diff=%.9g buffers=%d masks=%d pos=%d\n",
        mode,t.base,(int)result.size(),miss,alt,t.depth[node],node,checks,err,t.buffers,t.maskCalls,t.posCalls);
if(option_muse("copy"))muse_reuse().commit(t.base,result);
ja_taps().rows=nullptr;muse_commit(node);ja_timeline().done(t.base);
return result;

