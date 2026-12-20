// MuseChat Volta | Modified 2026-12-20 | GPL-3.0. See engine/CHANGES.md.
// Called just after the unmodified DFlash2 lattice has been evaluated.
// Nodes use conditional proposals without replacement under the same parent.
auto & t=*muse_branch();
GGML_ASSERT(!t.mode && result.empty() && result_q.empty());
t={};t.mode=atoi(getenv("MUSE_TREE"));t.base=dp.pos0;t.width=8;t.parent[0]=-1;
GGML_ASSERT(t.mode==1 || t.mode==2 || t.mode==8 || t.mode==9);
if(getenv("MUSE_JA_TAPS") && *muse_answer_phase()){
    auto & a=ja_taps();a.base=t.base;a.anchor=dp.id_last;a.rows=lattice+(size_t)beg*n_embd_dec;a.which[0]=0;
}
#include "tree.inc"
int which[8]={},counts[8]={}; unsigned used[8]={};
const int plan[]={-1,0,1,2,3,0,5,1};
float mass[8]={1},left[8]={1};
for(int j=1;j<8;++j) {
    if(t.mode>=8 && j>4){
        t.parent[j]=j==5?0:j-1;
        t.depth[j]=j-4;
        result.push_back(result[j-5]);
        result_q.push_back(result_q[j-5]);
        continue;
    }
    int p=t.mode>=8?j-1:plan[j];
    if(t.mode==2){
        float best=-1;
        for(int u=0;u<j;++u){
            float score=mass[u]*left[u];
            if(score>best){best=score;p=u;}
        }
    }
    t.parent[j]=p;
    t.depth[j]=t.depth[p]+1;
    const float * row=lattice+(size_t)(beg+t.depth[j])*n_embd_dec;
    const float * scores=row+16+which[p]*16;
    common_sampler_draft_q cand;cand.ids.resize(16);cand.q.resize(16);
    float mx=-INFINITY;
    for(int k=0;k<16;++k)if(!(used[p]>>k&1))mx=std::max(mx,scores[k]);
    GGML_ASSERT(std::isfinite(mx));
    float sum=0;
    for(int k=0;k<16;++k){
        cand.ids[k]=(llama_token)row[k];
        cand.q[k]=(used[p]>>k&1)?0.0f:std::exp((scores[k]-mx)*(option_muse("sharp") ? 1.55f : 1.f)/dp.temp);
        sum+=cand.q[k];
    }
    float u=(float)(rng()>>8)*(1.0f/16777216.0f),acc=0,concentration=0;
    int picked=-1,tail=-1;
    for(int k=0;k<16;++k){
        float q=(cand.q[k]/=sum);
        acc+=q;concentration+=q*q;
        if(q>0)tail=k;
        if(picked<0 && u<acc)picked=k;
    }
    picked=picked<0?tail:picked;
    GGML_ASSERT(picked>=0 && cand.q[picked]>0);
    which[j]=picked;if(getenv("MUSE_JA_TAPS"))ja_taps().which[j]=picked;
    used[p]|=1u<<picked;
    float hit=counts[p]++ ? .25f+.18f*concentration : .34f+.61f*concentration;
    if(option_muse("policy")){
        float top=*std::max_element(cand.q.begin(),cand.q.end());
        float first=.055f+.50f*top+.39f*std::pow(top,24.f);
        hit=counts[p]==1 ? first : std::max(.044f,(.061f+.15f*top)/(1.f+.38f*(counts[p]-2)));
    }
    mass[j]=mass[p]*left[p]*hit;
    left[p]*=(1-hit)*(option_muse("policy") ? (counts[p]==1 ? .48f : .72f) : .50f);
    left[j]=1;
    result.push_back(cand.ids[picked]);
    result_q.push_back(std::move(cand));
}


ja_timeline().candidates=JaTimeline::now();
