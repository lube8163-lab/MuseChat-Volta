"""Dense teacher forcing from the same pinned Q4_K tensors. Only the public and generated training bank."""
from tensors import *
DT=torch.float16
def layer(q,i):
    p='blk.%s.'%i
    return {name[len(p):-7]:mat(q,name,DT)for name in q.tables if name.startswith(p)}
def rope(a,c,s):
    u,v=a[...,::2],a[...,1::2]
    return torch.stack((u*c-v*s,v*c+u*s),-1).flatten(-2)
def block(h,w,local,c,s):
    b,n=h.shape[:2]
    x=norm(h,w['attn_norm'])
    q=norm(lin(x,w['attn_q']).view(b,n,32,128),w['attn_q_norm'])
    k=norm(lin(x,w['attn_k']).view(b,n,2,128),w['attn_k_norm'])
    v=lin(x,w['attn_v']).view(b,n,2,128)
    if local:q,k=rope(q,c,s),rope(k,c,s)
    args=[a.transpose(1,2).half() for a in (q,k,v)]
    z=F.scaled_dot_product_attention(*args,is_causal=True,enable_gqa=True).transpose(1,2).reshape(b,n,4096)
    z=lin(z.float()*lin(x,w['attn_gate']).sigmoid(),w['attn_output'])
    h=h+norm(z,w['post_attention_norm'],1e-8)
    x=norm(h,w['ffn_norm'])
    z=lin(F.silu(lin(x,w['ffn_gate']))*lin(x,w['ffn_up']),w['ffn_down'])
    return h+norm(z,w['post_ffw_norm'],1e-8)
class Teacher:
    def __init__(self,stream=False):
        d=GG(DRAFT)
        self.fc=mat(d,'fc.weight',DT)
        self.g=mat(d,'enc.output_norm.weight')
        self.q=q=GG(MAIN)
        self.E=mat(q,'token_embd.weight',DT)
        self.nt=mat(q,'output_norm.weight')
        self.stream=stream
        if not stream:
            self.ws=[layer(q,i)for i in range(52)]
            self.out=mat(q,'output.weight',DT)
    def __call__(self,seq,start):
        L=max(map(len,seq));N=len(seq)
        ids=cuda(np.stack([np.pad(x,(0,L-len(x)))for x in seq]),torch.long)
        h=norm(self.E[ids])
        phase=torch.arange(L,device='cuda')[:,None]*500000.**(-torch.arange(0,128,2,device='cuda')/128)
        c,s=phase.cos()[None,:,None,:],phase.sin()[None,:,None,:]
        record=[]
        for i in range(52):
            if i in (2,14,26,38,50):record.append(h.half())
            w=layer(self.q,i) if self.stream else self.ws[i]
            h=block(h,w,i%4!=3,c,s)
        if not h.isfinite().all():raise ValueError('nonfinite output')
        capture=torch.cat(record,2)
        x=norm(lin(capture,self.fc),self.g).half()
        values=norm(h,self.nt)
        out=mat(self.q,'output.weight',DT) if self.stream else self.out
        part=torch.cat([row[int(a):len(seq[j])]for j,(row,a) in enumerate(zip(values,start))])
        pairs=[]
        for sl in part.split(512):
            vals,keys=F.linear(sl.half(),out).topk(64)
            pairs.append((vals.float(),keys.int()))
        y=torch.cat([q[1]for q in pairs])
        l=torch.cat([q[0]for q in pairs])
        prob=F.softmax(20.*torch.tanh(l*(.1961161345243454/20.)),1)
        prob*=((prob.cumsum(1)-prob<.95)&(prob>=.05*prob[:,:1]))
        prob/=prob.sum(1,keepdim=True)
        return capture,x,ids,y,prob
@torch.no_grad()
def check(t,items,start):
    ref=np.load(HOME/'check.npz')
    h,x,ids,y,p=t(items[:2],start[:2])
    scores=[];cur=0
    for j,seq in enumerate(items[:2]):
        n=len(seq);a=start[j]
        exact=(y[cur:cur+n-a,0]==cuda(ref['top'+str(j)][a:])).float().mean()
        cos=F.cosine_similarity(h[j,:n:48].float(),cuda(ref['h'+str(j)]).float())
        layercos=F.cosine_similarity(h[j,:n:48].reshape(-1,5,6656).float(),cuda(ref['h'+str(j)]).reshape(-1,5,6656).float(),dim=-1)
        scores.append(dict(body=int(n-a),match=exact.item(),cos=cos.mean().item(),by_layer=layercos.mean(0).tolist()))
        cur+=n-a
    print(scores,flush=True)
    persist(HOME/'match.json',scores)
    assert all(s['match']>.935 and min(s['by_layer'])>.97 for s in scores)
@torch.no_grad()
def main():
    torch.manual_seed(192)
    stream='--stream' in sys.argv
    now=time.time()
    items,start,valid=examples()
    print('gpu',torch.cuda.get_device_name(0),len(items),flush=True)
    t=Teacher(stream)
    check(t,items,start)
    if stream or '--check' in sys.argv:return
    print('teacher ready',round(time.time()-now,2),flush=True)
    root=HOME/'examples';root.mkdir(exist_ok=True)
    index=sorted([i for i in range(len(items))if not (root/f'{i}.pt').exists()],key=lambda i:len(items[i]))
    tokens=0
    while index:
        b=max(2,min(16,5400//len(items[index[0]])))
        group=index[:b];del index[:b]
        seq=[items[j]for j in group]
        h,x,ids,y,p=t(seq,start[group]);del h
        cur=0
        x,ids,y,p=x.cpu(),ids.cpu(),y.cpu(),p.cpu()
        for j,i in enumerate(group):
            n=len(seq[j]);a=int(start[i]);m=n-a
            tmp=root/'chunk.tmp'
            torch.save(dict(x=x[j,:n].clone(),ids=ids[j,:n].clone(),start=a,y=y[cur:cur+m].clone(),p=p[cur:cur+m].clone(),index=i),tmp)
            os.replace(tmp,root/f'{i}.pt')
            cur+=m;tokens+=n
        if len(index)%160<b or not index:
            stat=dict(done=len(items)-len(index),seconds=time.time()-now,tokens=tokens,peak_gib=torch.cuda.max_memory_allocated()/2**30)
            persist(HOME/'teacher_progress.json',stat)
            print(stat,flush=True)
if __name__=='__main__':main()
