// MuseChat Volta | Modified 2026-12-20 | GPL-3.0. See engine/CHANGES.md.
// RMS(post) -> gain -> residual add -> RMS(pre) -> gain, one CUDA launch.
// Pattern described by ik_llama.cpp PR #2297 and chaOS' PostNormAddPreNorm.
// This implementation retains both graph outputs, including the residual taps.
#pragma once
static __device__ __forceinline__ float muse_norm_sum(float v, float *s) {
    const int lane=threadIdx.x&31, warp=threadIdx.x>>5;
    for(int d=16;d;d>>=1)v+=__shfl_down_sync(0xffffffff,v,d);
    if(!lane)s[warp]=v;
    __syncthreads();
    v=lane<16?s[lane]:0.0f;
    for(int d=16;d;d>>=1)v+=__shfl_down_sync(0xffffffff,v,d);
    v=__shfl_sync(0xffffffff,v,0);
    __syncthreads();
    return v;
}
static __global__ void __launch_bounds__(512) muse_post_add_pre(
    const float *x,const float *residual,const float *post,const float *pre,
    float *added,float *normalized,float eps1,float eps2) {
    constexpr int N=6656, R=N/512;
    __shared__ float scratch[16];
    float val[R],p[R],r[R],z[R],sum=0;
    int base=blockIdx.x*N;
#pragma unroll
    for(int j=0;j<R;++j){val[j]=x[base+threadIdx.x+j*512];sum+=val[j]*val[j];}
#pragma unroll
    for(int j=0;j<R;j++){int k=threadIdx.x+j*512;p[j]=post[k];r[j]=residual[base+k];z[j]=pre[k];}
    float scale=rsqrtf(muse_norm_sum(sum,scratch)/N+eps1);
    sum=0;
#pragma unroll
    for(int j=0;j<R;++j){
        int k=threadIdx.x+j*512;
        val[j]=(val[j]*scale)*p[j]+r[j];
        sum+=val[j]*val[j];
    }
    float scale2=rsqrtf(muse_norm_sum(sum,scratch)/N+eps2);
#pragma unroll
    for(int j=0;j<R;++j){
        int k=threadIdx.x+j*512;
        added[base+k]=val[j];normalized[base+k]=(val[j]*scale2)*z[j];
    }
}
static int muse_fuse_post_add_pre(ggml_backend_cuda_context *ctx,ggml_cgraph *g,int i){
    if(i+4>=g->n_nodes || g->nodes[i]->op!=GGML_OP_RMS_NORM)return 0;
    auto **n=g->nodes+i;
    if(!ggml_can_fuse_subgraph(g,i,{GGML_OP_RMS_NORM,GGML_OP_MUL,GGML_OP_ADD,GGML_OP_RMS_NORM,GGML_OP_MUL},{i+2,i+4}))return 0;
    const ggml_tensor *x=n[0]->src[0];
    const ggml_tensor *post=n[1]->src[0]==n[0]?n[1]->src[1]:n[1]->src[1]==n[0]?n[1]->src[0]:nullptr;
    const ggml_tensor *res=n[2]->src[0]==n[1]?n[2]->src[1]:n[2]->src[1]==n[1]?n[2]->src[0]:nullptr;
    const ggml_tensor *pre=n[4]->src[0]==n[3]?n[4]->src[1]:n[4]->src[1]==n[3]?n[4]->src[0]:nullptr;
    if(!post||!res||!pre||n[3]->src[0]!=n[2]||x->ne[0]!=6656||ggml_nelements(post)!=6656||ggml_nelements(pre)!=6656)return 0;
    for(auto *t:{x,post,res,pre,(const ggml_tensor*)n[2],(const ggml_tensor*)n[4]})
        if(t->type!=GGML_TYPE_F32||!ggml_is_contiguous(t))return 0;
    if(!ggml_are_same_shape(x,res)||!ggml_are_same_shape(x,n[2])||!ggml_are_same_shape(x,n[4]))return 0;
    float eps1,eps2;memcpy(&eps1,n[0]->op_params,4);memcpy(&eps2,n[3]->op_params,4);
    muse_post_add_pre<<<ggml_nrows(x),512,0,ctx->stream()>>>(
        (const float*)x->data,(const float*)res->data,(const float*)post->data,(const float*)pre->data,
        (float*)n[2]->data,(float*)n[4]->data,eps1,eps2);
    CUDA_CHECK(cudaGetLastError());
    static bool logged=false;
    if(!logged){fprintf(stderr,"MUSE_COMBINED fused post-add-pre norm\n");logged=true;}
    return 4;
}
