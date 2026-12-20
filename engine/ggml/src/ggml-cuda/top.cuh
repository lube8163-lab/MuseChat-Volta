// MuseChat Volta | Modified 2026-12-20 | GPL-3.0. See engine/CHANGES.md.
// Exact top K for Muse's large projection. One register per value/id.
// Warp shuffles for short strides, shared memory for cross-warp stages.
// Lower vocabulary index wins equal values, including +/-zero.
#pragma once
template<int N,bool First>
static __global__ void __launch_bounds__(N) muse_rank(
    const float* __restrict__ x, const int* __restrict__ ix, int size,
    float* __restrict__ y,int* __restrict__ iy,int keep) {
    __shared__ float sv[N];
    __shared__ int si[N];
    int t=threadIdx.x,j=t+blockIdx.x*N,r=blockIdx.y*size+j;
    float v=j<size?x[r]:__int_as_float(0xff800000);
    if(isnan(v))v=__int_as_float(0xff800000);
    int id=j<size?(First?j:ix[r]):INT_MAX;
#pragma unroll
    for(int k=2;k<=N;k*=2){
#pragma unroll
        for(int s=k/2;s;s>>=1){
            float w;int other;
            if(s>=32){
                sv[t]=v;si[t]=id;
                __syncthreads();
                w=sv[t^s];other=si[t^s];
                __syncthreads();
            }else{
                w=__shfl_xor_sync(0xffffffff,v,s);
                other=__shfl_xor_sync(0xffffffff,id,s);
            }
            bool wants_high=((t&k)!=0)==((t&s)!=0);
            bool better=w>v || (v==w && other<id);
            if(better==wants_high){v=w;id=other;}
        }
    }
    if(t<keep){
        int pos=(blockIdx.y*gridDim.x+blockIdx.x)*keep+t;
        if(y)y[pos]=v;
        iy[pos]=id;
    }
}
#ifndef TEST_RANK
static bool muse_top(ggml_backend_cuda_context&ctx,ggml_tensor*dst){
    const auto *src=dst->src[0];
    int k=dst->ne[0],size=src->ne[0],n=ggml_nrows(src);
    if((k!=64&&k!=16)||n<1||n>16||size<32768||size>202048||
        src->type!=GGML_TYPE_F32||dst->type!=GGML_TYPE_I32||
        !ggml_is_contiguous(src)||!ggml_is_contiguous(dst))return false;
    constexpr int N=512;
    int blocks=(size+N-1)/N;
    size_t count=(size_t)n*blocks*k;
    ggml_cuda_pool_alloc<float> values(ctx.pool(),count*2);
    ggml_cuda_pool_alloc<int> indices(ctx.pool(),count*2);
    muse_rank<N,true><<<dim3(blocks,n),N,0,ctx.stream()>>>((const float*)src->data,nullptr,size,values.get(),indices.get(),k);
    int cur=0;
    do{
        size=blocks*k;blocks=(size+N-1)/N;
        auto next=(1-cur)*count;
        muse_rank<N,false><<<dim3(blocks,n),N,0,ctx.stream()>>>(
          values.get()+cur*count,indices.get()+cur*count,size,
          blocks==1?nullptr:values.get()+next,blocks==1?(int*)dst->data:indices.get()+next,k);
        cur^=1;
    }while(blocks>1);
    CUDA_CHECK(cudaGetLastError());
    static bool seen[2]={};
    if(!seen[k==64]){fprintf(stderr,"MUSE_RANK n=%d k=%d\n",(int)src->ne[0],k);seen[k==64]=true;}
    return true;
}
#endif
