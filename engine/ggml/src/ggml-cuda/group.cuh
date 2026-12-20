// MuseChat Volta | Modified 2026-12-20 | GPL-3.0. See engine/CHANGES.md.
// Volta grouped attention. Reuse the same KV tile across eight speculative queries
// and two adjacent heads. Split over 128 keys then combine in FP32 by log-sum-exp.
#pragma once
#include <mma.h>
#include "attention.cuh"
static __global__ void __launch_bounds__(256) muse_group8(MuseRows a,float *tmp,float2 *stats) {
#if __CUDA_ARCH__ >= 700
    namespace w=nvcuda::wmma;
    int t=threadIdx.x, lane=t%32, warp=t/32;
    int base=blockIdx.x*2, first=blockIdx.y*128;
    int kv=base/16;
    const half *k=(const half*)(a.k+kv*a.kh+first*a.ks);
    const half *v=(const half*)(a.v+kv*a.vh+first*a.vs);
    __shared__ __align__(32) half q[16][136];
    __shared__ __align__(32) float score[16][132];
    __shared__ __align__(32) half weight[16][136];
    int row=t>>4,j=(t&15)*8;
    auto input=(const float4*)(a.q+(row&7)*a.qs+(base+(row>>3))*a.qh);
    float4 x=input[j/4],y=input[j/4+1];
    half2 *z=(half2*)&q[row][j];
    z[0]=__floats2half2_rn(x.x,x.y);z[1]=__floats2half2_rn(x.z,x.w);
    z[2]=__floats2half2_rn(y.x,y.y);z[3]=__floats2half2_rn(y.z,y.w);
    __syncthreads();
    {
        w::fragment<w::matrix_a,16,16,16,half,w::row_major> Q;
        w::fragment<w::matrix_b,16,16,16,half,w::col_major> K;
        w::fragment<w::accumulator,16,16,16,float> D;
        w::fill_fragment(D,0.0f);
#pragma unroll
        for(int d=0;d<128;d+=16){
            w::load_matrix_sync(Q,&q[0][d],136);
            w::load_matrix_sync(K,k+warp*16*(a.ks/2)+d,a.ks/2);
            w::mma_sync(D,Q,K,D);
        }
        w::store_matrix_sync(&score[0][warp*16],D,132,w::mem_row_major);
    }
    __syncthreads();
    const int block=(blockIdx.y*16+blockIdx.x);
    const auto *m=(const half*)(a.mask+a.ms*warp)+first;
#pragma unroll
    for(int r=warp;r<16;r+=8) {
        float f[4];float mx=-INFINITY;
#pragma unroll
        for(int i=0;i<4;++i){
            int pos=lane+i*32;
            float mask=__half2float(m[pos]);
            f[i]=mask==-INFINITY?mask:score[r][pos]*a.scale+mask;
            mx=fmaxf(mx,f[i]);
        }
#pragma unroll
        for(int d=16;d;d>>=1)mx=fmaxf(mx,__shfl_xor_sync(0xffffffff,mx,d));
        float sum=0;
#pragma unroll
        for(int i=0;i<4;++i){
            float u=mx==-INFINITY?0.0f:__expf(f[i]-mx);
            weight[r][lane+32*i]=__float2half_rn(u);sum+=u;
        }
#pragma unroll
        for(int d=16;d;d>>=1)sum+=__shfl_xor_sync(0xffffffff,sum,d);
        if(!lane)stats[block*16+r]=make_float2(mx,sum);
    }
    __syncthreads();
    w::fragment<w::matrix_a,16,16,16,half,w::row_major> W;
    w::fragment<w::matrix_b,16,16,16,half,w::row_major> V;
    w::fragment<w::accumulator,16,16,16,float> D;
    w::fill_fragment(D,0.0f);
#pragma unroll
    for(int d=0;d<128;d+=16){
        w::load_matrix_sync(W,&weight[0][d],136);
        w::load_matrix_sync(V,v+d*(a.vs/2)+warp*16,a.vs/2);
        w::mma_sync(D,W,V,D);
    }
    w::store_matrix_sync(tmp+block*2048+warp*16,D,128,w::mem_row_major);
#endif
}
template<int Chunks>
static __global__ void muse_combine8(MuseRows a,const float* tmp,const float2* stats){
    const int lane=threadIdx.x&31;
    int k=blockIdx.x*4+threadIdx.x/32,group=k/16,r=k%16;
    int hd=group*2+(r>>3);
    float mx=-INFINITY,w[Chunks],sum=0;
#pragma unroll
    for(int i=0;i<Chunks;i++)mx=fmaxf(mx,stats[k+i*256].x);
#pragma unroll
    for(int i=0;i<Chunks;i++){
        float2 part=stats[k+i*256];
        w[i]=part.y==0?0.0f:__expf(part.x-mx);
        sum+=w[i]*part.y;
    }
    float4 y=make_float4(0,0,0,0);
#pragma unroll
    for(int i=0;i<Chunks;i++){
        float4 x=((const float4*)(tmp+128*(i*256+k)))[lane];
        if(w[i]>0){y.x+=w[i]*x.x;y.y+=w[i]*x.y;y.z+=w[i]*x.z;y.w+=w[i]*x.w;}
    }
    float inv=sum>0?1.0f/sum:0.0f;
    ((float4*)a.out)[((r&7)*32+hd)*32+lane]=make_float4(y.x*inv,y.y*inv,y.z*inv,y.w*inv);
}
static void muse_gqa8(MuseRows a,float *tmp,float2 *stats,cudaStream_t stream){
    const int chunks=a.nkv/128;
    muse_group8<<<dim3(16,chunks),256,0,stream>>>(a,tmp,stats);
#define MUSE_JOIN(C) case C: muse_combine8<C><<<64,128,0,stream>>>(a,tmp,stats);break
    switch(chunks){
        MUSE_JOIN(2);MUSE_JOIN(4);MUSE_JOIN(6);MUSE_JOIN(8);MUSE_JOIN(10);
        MUSE_JOIN(12);MUSE_JOIN(14);MUSE_JOIN(16);
    }
#undef MUSE_JOIN
}
