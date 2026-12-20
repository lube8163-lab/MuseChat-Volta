// MuseChat Volta | Modified 2026-12-20 | GPL-3.0. See engine/CHANGES.md.
#include "branch.h"
static MuseBranch state_muse = {};
extern "C" LLAMA_API MuseBranch * muse_branch(){return &state_muse;}
static void muse_watch(llama_kv_cells & c, uint32_t & h) {
    auto & t=state_muse;
    for (int j=0;j<t.buffers;++j) if(t.cells[j]==&c) return;
    GGML_ASSERT(t.buffers<6);
    t.cells[t.buffers]=&c;
    t.heads[t.buffers++]=&h;
}
// The cache is addressed by metadata. K already used the logical rotary position.
// Never use seq_add(delta) here, as that would rotate a second time.
extern "C" LLAMA_API void muse_commit(int node) {
    MuseBranch & t=state_muse;
    GGML_ASSERT(t.mode && node>=0 && node<t.width);
    if (t.posCalls<2 || !t.maskCalls || t.buffers<2) {
        fprintf(stderr,"MUSE incomplete mask=%d pos=%d buffers=%d base=%d\n",t.maskCalls,t.posCalls,t.buffers,t.base);
        GGML_ABORT("Incomplete tree");
    }
    int path[16]={};
    for(int j=node;j>0;j=t.parent[j]) path[t.depth[j]]=j;
    if(node!=t.depth[node]) {
        for(int b=0;b<t.buffers;++b) {
            auto & c=*static_cast<llama_kv_cells *>(t.cells[b]);
            uint32_t & h=*t.heads[b];
            const auto tail=c.seq_pos_range(0,t.base,t.base+t.width);
            GGML_ASSERT((int)tail.size()==t.width);
            uint32_t loc[16]={};
            for(auto i:tail)loc[c.pos_get(i)-t.base]=i;
            for(int j=1;j<t.width;++j) {
                uint32_t i=loc[j];GGML_ASSERT(c.pos_get(i)==t.base+j && c.seq_count(i)==1);
                const int d=t.depth[j];
                if(path[d]==j && d==j)continue;
                auto ext=c.ext_get(i);
                c.rm(i);
                if(path[d]!=j){h=std::min(h,i);continue;}
                if(ext.x==t.base+j)ext.x=t.base+d;
                if(ext.y==t.base+j)ext.y=t.base+d;
                c.pos_set(i,t.base+d);
                c.ext_set(i,ext);c.seq_add(i,0);
            }
            GGML_ASSERT(c.seq_pos_max(0)==t.base+t.depth[node]);
        }
    }
    t.mode=0;
}
// Copy the correct SWA/history mask for this depth from the original causal
// rows, then overwrite the eight new columns with this node's ancestors only.
template<class T> static void muse_mask(const llama_kv_cells & c,T * a,int64_t stride) {
    auto & t=state_muse;
    const auto tail=c.seq_pos_range(0,t.base,t.base+t.width);
    GGML_ASSERT((int)tail.size()==t.width);
    uint32_t col[16]={};
    for(auto i:tail){GGML_ASSERT(i<stride);col[c.pos_get(i)-t.base]=i;}
    for(int j=t.width-1;j>=0;--j) {
        T * dst=a+j*stride;
        if(t.depth[j]!=j) std::memcpy(dst,a+t.depth[j]*stride,stride*sizeof(T));
        for(int k=0;k<t.width;++k)dst[col[k]]=llama_cast<T>(-INFINITY);
        for(int k=j;k>=0;k=t.parent[k]) dst[col[k]]=llama_cast<T>(0.0f);
    }
    ++t.maskCalls;
}

