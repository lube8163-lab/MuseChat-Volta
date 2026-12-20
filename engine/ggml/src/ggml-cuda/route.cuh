// MuseChat Volta | Modified 2026-12-20 | GPL-3.0. See engine/CHANGES.md.
#include "group.cuh"
static bool muse_fused_rows(ggml_backend_cuda_context &ctx,ggml_tensor *out){
    static const int policy=getenv("MUSE_CORE")?atoi(getenv("MUSE_CORE")):0;
    if(!(policy&2))return false;
    const ggml_tensor *q=out->src[0],*k=out->src[1],*v=out->src[2],*m=out->src[3];
    if(!q||!k||!v||!m||out->src[4]||!ggml_is_contiguous(out)||out->type!=GGML_TYPE_F32||
       q->type!=GGML_TYPE_F32||k->type!=GGML_TYPE_F16||v->type!=GGML_TYPE_F16||m->type!=GGML_TYPE_F16||
       q->ne[0]!=128||q->ne[2]!=32||q->ne[3]!=1||k->ne[0]!=128||k->ne[2]!=2||k->ne[3]!=1||
       v->ne[0]!=128||v->ne[2]!=2||v->ne[3]!=1||v->ne[1]!=k->ne[1]||
       q->nb[0]!=4||k->nb[0]!=2||v->nb[0]!=2||m->nb[0]!=2||
       m->ne[0]!=k->ne[1]||m->ne[1]<q->ne[1]||m->ne[2]!=1||m->ne[3]!=1||
       ggml_get_op_params_i32(out,4)!=0||ggml_get_op_params_i32(out,5)!=0)return false;
    int nq=int(q->ne[1]),nk=int(k->ne[1]);
    if((nq!=4&&nq!=8&&nq!=16)||nk<=0||nk%32)return false;
    if((uintptr_t(q->data)|uintptr_t(k->data)|uintptr_t(v->data)|q->nb[1]|q->nb[2]|k->nb[1]|k->nb[2]|v->nb[1]|v->nb[2])&15)return false;
    float par[3];memcpy(par,out->op_params,sizeof(par));
    if(par[1]!=0||par[2]!=0)return false;
    int limit=nq==4?256:512;
    const bool grouped=nq==8 && nk>=256 && nk%256==0 && nk<=2048 &&
        !((uintptr_t(k->data)|uintptr_t(v->data)|k->nb[2]|v->nb[2])&31);
    if(grouped)limit=2048;
    static bool seen[17][33]={};
    if(nk<=8192 && !seen[nq][nk/256]){
        fprintf(stderr,"MUSE_ATTENTION q=%d kv=%d fused=%d\n",nq,nk,int(nk<=limit));
        seen[nq][nk/256]=true;
    }
    if(nk>limit)return false;
    MuseRows a={(const char*)q->data,(const char*)k->data,(const char*)v->data,(const char*)m->data,(float*)out->data,
            int(q->nb[1]),int(q->nb[2]),int(k->nb[1]),int(k->nb[2]),int(v->nb[1]),int(v->nb[2]),int(m->nb[1]),nk,par[0]};
    if(grouped){
        ggml_cuda_pool_alloc<float> tmp(ctx.pool(),(nk/128)*32768);
        ggml_cuda_pool_alloc<float2> stats(ctx.pool(),(nk/128)*256);
        muse_gqa8(a,tmp.get(),stats.get(),ctx.stream());
        CUDA_CHECK(cudaGetLastError());
        static bool used=false;
        if(!used){fprintf(stderr,"MUSE_GROUPED8 KV=%d\n",nk);used=true;}
        return true;
    }
    muse_rows<<<dim3(32,nq),256,0,ctx.stream()>>>(a);
    CUDA_CHECK(cudaGetLastError());return true;
}

