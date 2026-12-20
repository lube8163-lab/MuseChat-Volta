"""Japanese distillation on the resident dense teacher's sparse distributions.
Replay actual misses and short openings without changing the verifier's filters."""
from blocks import *
import random,argparse
def load(i):
    return torch.load(HOME/'examples'/f'{i}.pt',map_location='cpu',weights_only=True,mmap=True)
class Policy:
    def __init__(self,n):
        m=np.load(HOME/'map.npz')
        self.v=cuda(m['ids'],torch.long)
        self.g=cuda(m['gate']).float()
        self.d=GG(DRAFT)
        self.W=head_weight()
        self.prev=mat(self.d,'selector_predecessor.weight',torch.float16)
        self.nxt=mat(self.d,'selector_successor.weight',torch.float16)[self.v]
        alias=torch.full((202048,),len(self.v),device='cuda',dtype=torch.long)
        alias[self.v]=torch.arange(len(self.v),device='cuda')
        self.rel=alias
        init=torch.load(HOME/'init.pt',map_location='cpu',weights_only=True)
        for k in ('entry','exit','query'):setattr(n,k,nn.Parameter(torch.zeros_like(init[k],device='cuda')))
        n.load_state_dict(init)
        n.U=nn.Parameter(torch.randn(64,6656,device='cuda')/math.sqrt(6656))
        n.V=nn.Parameter(torch.zeros(len(self.v),64,device='cuda'))
        self.n=n
        self.cols=torch.arange(7,device='cuda')[None,:]
        self.wx=cuda([1.20,1.18,.94,.72,.5,.29,.18])
        self.sw=cuda([1.2,1.,.88,.62,.38,.24,.15])
    def forward(self,x,seq,target,mass,a,training):
        n=self.n
        h=n(x,seq,a).reshape(-1,6656)
        z=lin(h,self.W)+F.linear(F.linear(h,n.U),n.V)
        val,idx=z.topk(16,1)
        off=(a[:,None]+self.cols).reshape(-1)
        ids=seq[off]
        state=self.rel[ids]
        prev=self.prev[ids].float()+n.entry[state.clamp_max(len(self.v)-1)]*(state<len(self.v))[:,None]
        g=F.linear(h,self.g+n.query)*prev
        nxt=(self.nxt.float()+n.exit).bfloat16()
        pair=lin(g,nxt)
        yi=self.rel[target[off].long()]
        prob=mass[off]
        p=prob*(yi<len(self.v))
        lp=yi.clamp_max(len(self.v)-1)
        y=((idx[:,:,None]==yi[:,None,:])*prob[:,None,:]).sum(2)
        q=val+pair.gather(1,idx)
        pred=F.softmax(1.55*q,1)
        rank=q.argsort(1,descending=True)
        ordered=y.gather(1,rank)
        ov=torch.minimum(pred,y).sum(1)
        ok=y>=.008
        viable=(ordered[:,0]>=.008).float()
        viable2=(ordered[:,:2].amax(1)>=.008).float()
        joint=-(F.log_softmax((z+pair)*1.25,-1).gather(1,lp)*p).sum(1)
        if not training:
            return torch.stack([y.sum(1),ordered[:,0],viable,viable2,ov,joint],1).reshape(-1,7,6)
        uni=-(F.log_softmax(z*1.13,-1).gather(1,lp)*p).sum(1)
        margin=F.softplus(q.masked_fill(ok,-1000).amax(1)-q.masked_fill(~ok,-1000).amax(1)+.3)*ok.any(1).float()
        # Give the marginal projection an explicit loss on tokens outside its current top 16.
        miss=((~(idx[:,:,None]==yi[:,None,:]).any(1))*p).detach()
        cover=(F.softplus(val[:,15:]-z.gather(1,lp)+.35)*miss).sum(1)
        reach=y.detach().sum(1).view(-1,7).clamp(.08,1)*.72+.28
        reach=F.pad(reach[:,:-1].cumprod(1),(1,0),value=1)
        loss=((.73*joint+.27*uni-1.14*ov+.19*margin+.22*cover).view(-1,7)*self.wx*(.32+.68*reach)).mean()
        difficulty=1.-(.4*viable+.35*viable2+.25*ov.detach()).reshape(-1,7)
        return loss,(difficulty*self.sw).sum(1).detach()
def tensors(sz,bs):
    z=lambda shape,dt:torch.zeros(shape,device='cuda',dtype=dt)
    return (z((sz,6656),torch.float16),z(sz,torch.long),z((sz,64),torch.int32),z((sz,64),torch.float32),z(bs,torch.long))
def fill(buf,row,anc):
    x,ids,y,p,a=buf
    m=len(row['ids']);j=row['start']
    x[:m].copy_(row['x'],non_blocking=True)
    ids[:m].copy_(row['ids'],non_blocking=True)
    y[j:m].copy_(row['y'],non_blocking=True)
    p[j:m].copy_(row['p'],non_blocking=True)
    a.copy_(torch.as_tensor(anc),non_blocking=True)
def selection(row,bs,tough):
    st=row['start'];sz=len(row['ids'])-st-7
    a=np.random.randint(0,sz,bs)+st
    a[:bs//8]=np.random.randint(0,min(sz,40),bs//8)+st
    if tough is not None:a[-len(tough):]=tough
    return a
def main():
    ap=argparse.ArgumentParser()
    ap.add_argument('--epochs',type=int,default=4)
    ap.add_argument('--bs',type=int,default=48)
    ap.add_argument('--small',action='store_true')
    args=ap.parse_args()
    torch.manual_seed(6361);np.random.seed(8105);random.seed(1613)
    init=time.time()
    seq,starts,dev=examples()
    train=[i for i in range(len(seq))if not dev[i]]
    val=[i for i in range(len(seq))if dev[i]]
    if args.small:train=[0,1];val=[0,1];args.bs=12;args.epochs=1
    print('start',torch.cuda.get_device_name(0),len(train),len(val),flush=True)
    net=Network((mat(GG(MAIN),'token_embd.weight',torch.float16),torch.arange(202048,device='cuda')))
    head=Policy(net)
    rates=dict(query=.000025,entry=.0014,exit=.0065,norms=.000055,base=.00011,a=.000052,b=.00021,out=.000075,U=.000102,V=.000127)
    def group(k):return 'base'if '.base.'in k else 'norms'if '.norms.'in k else k.split('.')[-1]
    groups=[dict(params=[p for k,p in net.named_parameters()if group(k)==g],lr=lr,g=g)for g,lr in rates.items()]
    opt=torch.optim.AdamW(groups,betas=(.9,.98),weight_decay=.012,fused=True)
    meta=dict(train=len(train),valid=len(val),steps_per_epoch=len(train),bs=args.bs,rates=rates,params=sum(p.numel()for p in net.parameters()),
              columns=['mass16','mass1','eligible1','eligible2','overlap','CE'],epochs=[])
    @torch.no_grad()
    def validate(e):
        vs=[];orig=[]
        torch.manual_seed(6361)
        for i in val:
            row=load(i)
            anchor=np.linspace(row['start'],len(row['ids'])-8,min(80,len(row['ids'])-row['start']-7),dtype=np.int64)
            b=tensors(len(row['ids']),len(anchor));fill(b,row,anchor)
            z=head.forward(*b,False)
            vs.append(z)
            if i<372:orig.append(z)
        m=torch.cat(vs).mean(0)
        orig=torch.cat(orig).mean(0)
        def rank(v):return ((v@cuda([.12,.2,.22,.26,.20,-.007]))*head.sw).sum()/head.sw.sum()
        total=.58*rank(m)+.42*rank(orig)
        score=float(total.item());assert math.isfinite(score)
        rec=dict(epoch=e,elapsed=time.time()-init,score=score,all=m.tolist(),prior=orig.tolist(),peak_gib=torch.cuda.max_memory_allocated()/2**30)
        print('eval',e,round(score,6),'top2',np.round(m[:,3].cpu().numpy(),3),'original',np.round(orig[:,3].cpu().numpy(),3),round(rec['elapsed'],1),flush=True)
        meta['epochs'].append(rec)
        return score
    best=validate(0);meta['best']=0;persist('fit.json',meta)
    hard={};bs=args.bs
    for epoch in range(1,args.epochs+1):
        order=train[:]+[i for i in train if i<132]*2
        random.shuffle(order)
        for t,i in enumerate(order):
            r=load(i)
            step=(epoch-1)*len(order)+t
            f=min(1.,(step+5)/280)*(.54+.46*math.cos(step*math.pi/(args.epochs*len(order))))
            for g in opt.param_groups:g['lr']=rates[g['g']]*f
            a=selection(r,bs,hard.get(i))
            v=tensors(len(r['ids']),bs)
            fill(v,r,a)
            opt.zero_grad(set_to_none=True)
            loss,score=head.forward(*v,True)
            if i<132:loss=loss*1.22
            loss.backward()
            grad=nn.utils.clip_grad_norm_(net.parameters(),1.)
            opt.step()
            hard[i]=a[score.topk(bs//5).indices.cpu().numpy()]
            if t%250==0 or t==20:
                assert grad.isfinite() and loss.isfinite()
                print('step',epoch,t,round(loss.item(),4),'elapsed',round(time.time()-init,2),round(torch.cuda.max_memory_allocated()/2**30,2),flush=True)
        s=validate(epoch)
        if s>best:
            best=s;meta['best']=epoch
            tmp=Path('new.npz')
            np.savez(tmp,**{k:v.detach().cpu().numpy()for k,v in net.state_dict().items()})
            os.replace(tmp,Path('model%d.npz'%epoch))
        persist('fit.json',meta)
        if Path('finish_epoch').exists():break
    print('finished',meta['best'],flush=True)
if __name__=='__main__':main()
