// MuseChat Volta | Modified 2026-12-20 | GPL-3.0. See engine/CHANGES.md.
// Muse Glimmer D128, Q32/KV2, single conversation. The full slice of scores
// fits in shared memory for short histories. One CTA completes one query/head.
// Float dots and probabilities. F16 keys, values and masks are never rewritten.
#pragma once
#include <cuda_fp16.h>
#include <cuda_runtime.h>
#include <cmath>
#include <cstdint>
struct MuseRows {
    const char *q,*k,*v,*mask;
    float *out;
    int qs,qh,ks,kh,vs,vh,ms,nkv;
    float scale;
};
template<bool Maximum>
static __device__ __forceinline__ float muse_rows_reduce(float x,float *scratch){
    int tx=threadIdx.x,lane=tx%32,warp=tx/32;
#pragma unroll
    for(int d=16;d;d>>=1){
        float y=__shfl_xor_sync(0xffffffff,x,d);
        x=Maximum?fmaxf(x,y):x+y;
    }
    if(lane==0)scratch[warp]=x;
    __syncthreads();
    x=scratch[lane%8];
#pragma unroll
    for(int d=4;d;d>>=1){
        float y=__shfl_xor_sync(0xffffffff,x,d);
        x=Maximum?fmaxf(x,y):x+y;
    }
    __syncthreads();
    return x;
}
static __global__ void __launch_bounds__(256) muse_rows(MuseRows a){
    __shared__ float scores[2048];
    __shared__ float scratch[8];
    __shared__ __align__(16) float result[8][128];
    int tx=threadIdx.x,lane=tx%32,warp=tx/32;
    int row=blockIdx.y,hd=blockIdx.x,kv=hd/16;
    const float4 *q=(const float4*)(a.q+row*a.qs+hd*a.qh);
    const char *k=a.k+kv*a.kh,*v=a.v+kv*a.vh;
    const half *mask=(const half*)(a.mask+row*a.ms);
    int l=tx%16;
    float4 q0=q[2*l], q1=q[2*l+1];
    for(int j=tx/16;j<a.nkv;j+=16){
        uint4 word=((const uint4*)(k+j*a.ks))[l];
        const half2 *h=(const half2*)&word;
        float2 k0=__half22float2(h[0]),k1=__half22float2(h[1]),k2=__half22float2(h[2]),k3=__half22float2(h[3]);
        float x=(q0.x*k0.x+q0.y*k0.y)+(q0.z*k1.x+q0.w*k1.y)+(q1.x*k2.x+q1.y*k2.y)+(q1.z*k3.x+q1.w*k3.y);
#pragma unroll
        for(int d=8;d;d>>=1)x+=__shfl_xor_sync(0xffffffff,x,d,16);
        if(!l){float m=__half2float(mask[j]);scores[j]=m==-INFINITY ? m : x*a.scale+m;}
    }
    __syncthreads();
    float mx=-INFINITY;
    for(int j=tx;j<a.nkv;j+=256)mx=fmaxf(mx,scores[j]);
    mx=muse_rows_reduce<true>(mx,scratch);
    float sum=0;
    for(int j=tx;j<a.nkv;j+=256){
        float e=mx==-INFINITY ? 0.0f : expf(scores[j]-mx);
        scores[j]=e;sum+=e;
    }
    sum=muse_rows_reduce<false>(sum,scratch);
    float4 r=make_float4(0,0,0,0);
#pragma unroll 4
    for(int j=warp;j<a.nkv;j+=8) {
        uint2 word=((const uint2*)(v+j*a.vs))[lane];
        const half2 *h=(const half2*)&word;
        float2 v0=__half22float2(h[0]),v1=__half22float2(h[1]);
        float w=scores[j];
        if(w>0){r.x+=w*v0.x;r.y+=w*v0.y;r.z+=w*v1.x;r.w+=w*v1.y;}
    }
    ((float4*)result[warp])[lane]=r;
    __syncthreads();
    if(tx<128){
        float z=0;
#pragma unroll
        for(int j=0;j<8;j++)z+=result[j][tx];
        a.out[(row*32+hd)*128+tx]=sum>0?z/sum:0.0f;
    }
}

