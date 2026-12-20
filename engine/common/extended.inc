// MuseChat Volta | Modified 2026-12-20 | GPL-3.0. See engine/CHANGES.md.
// Select a whole seven-node tree, using all future conditional scores already on the CPU.
// The target sampler and repetition guard are unchanged. The recurrence prices the
// expected number of additional verified tokens for each prefix of siblings.
if (muse_reuse().direct && muse_dynamic_option("MUSE_FLOW") && strstr(muse_dynamic_option("MUSE_FLOW"),"budget")) {
#include "values.inc"
#include "jp.inc"
    struct Plan {int extra=-1,word=-1;
        float best[8]={};
        int child[7]={};
        unsigned char count[8][7]={};
    } opt[7][16];
    for(int d=6;d>=0;--d){
        const float *row=lattice+(size_t)(beg+d+1)*n_embd_dec;
        const int cap=7-d;
        for(int r=0;r<(d?16:1);++r){
            auto &o=opt[d][r];
            float sc[16];std::copy_n(row+16+16*r,16,sc);
#include "lookup.inc"
            const float *s=sc;
            const float mx=*std::max_element(s,s+16);
            float a[16],total=0;
            int order[16];
            for(int k=0;k<16;++k){
                total+=a[k]=std::exp(s[k]-mx);order[k]=k;
            }
            std::sort(order,order+16,[s](int i,int j){return s[i]==s[j]?i<j:s[i]>s[j];});
            float left=1.f,earn[7];
            const int group=d<2?d:(d<4?2:3);
            for(int k=0;k<cap;++k){
                o.child[k]=order[k];
                const float p=a[order[k]]/total;
                int bin=0;while(bin<18 && p>cut[bin])++bin;
                const float price=val[group*3+std::min(k,2)][bin];
                earn[k]=std::min(k?earn[k-1]:.99f,std::min(.92f*left,price));
                left-=earn[k];
            }
            // 7x7 knapsack. Extra budget pays for descendants of any offered child.
            for(int k=0;k<cap;++k){
                for(int b=cap;b>=1;--b){
                    float z=o.best[b];int how=0;
                    for(int m=1;m<=b;++m){
                        if(b-m<k || (order[k]==o.extra && m>1))continue;
                        const float gain=earn[k]*(1.f+(m>1?opt[d+1][order[k]].best[m-1]:0.f));
                        float y=o.best[b-m]+gain;
                        if(y>z){z=y;how=m;}
                    }
                    if(how){
                        o.best[b]=z;
                        for(int i=0;i<k;i++)o.count[b][i]=o.count[b-how][i];
                        o.count[b][k]=how;
                    }
                }
            }
        }
    }
    int remain[8]={7},which[8]={},allocated=1,rootcount=0;
    for(int p=0;p<allocated;++p)if(remain[p]){
        int d=t.depth[p];
        const float *row=lattice+(size_t)(beg+d+1)*n_embd_dec;
        auto &o=opt[d][which[p]];
        for(int i=0;i<7;i++){
            int m=o.count[remain[p]][i];if(!m)continue;
            int k=o.child[i];int j=allocated++;
            GGML_ASSERT(j<8);
            t.parent[j]=p;t.depth[j]=d+1;which[j]=k;remain[j]=m-1;
            if(!p)++rootcount;
            common_sampler_draft_q cand;
            cand.ids.resize(16);cand.q.resize(16);
            for(int l=0;l<16;++l){cand.ids[l]=l==o.extra?o.word:(llama_token)row[l];cand.q[l]=(l==k?1.f:0.f);}
            if(o.extra==k && getenv("MUSE_DIAG"))fprintf(stderr,"RELAY_ADD %d %d %d\n",t.base,d,j);
            result.push_back(cand.ids[k]);result_q.push_back(std::move(cand));
        }
    }
    GGML_ASSERT(allocated==8);
    if(getenv("MUSE_DIAG"))fprintf(stderr,"MUSE_VALUE %d %d\nRELAY_DP %d %.4f\n",t.base,rootcount,t.base,opt[0][0].best[7]);
    ja_timeline().candidates=JaTimeline::now();
    continue;
}

