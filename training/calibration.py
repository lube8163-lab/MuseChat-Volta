"""Refit the 12 conditional utility curves on the new checkpoint, using training answers only."""
from fit import *
import json
@torch.no_grad()
def calibrate():
    import sys
    tiny='--tiny'in sys.argv
    torch.manual_seed(7302);np.random.seed(510)
    run=json.loads((HOME/'fit.json').read_text())['best']
    start_time=time.time()
    net=Network((mat(GG(MAIN),'token_embd.weight',torch.float16),torch.arange(202048,device='cuda')))
    head=Policy(net)
    with np.load(HOME/('model%d.npz'%run),allow_pickle=False)as f:net.load_state_dict({k:torch.from_numpy(f[k])for k in f.files})
    _,_,dev=examples()
    results=[]
    for i,skip in enumerate(dev):
        if skip:continue
        if tiny and i>=8:break
        if i%500==0:print(i,round(time.time()-start_time,2),flush=True)
        r=load(i)
        size=len(r['ids'])
        anchors=np.random.choice(np.arange(r['start'],size-7),size=min(68 if i<372 else 24,size-r['start']-7),replace=False)
        b=tensors(size,len(anchors));fill(b,r,anchors)
        x,seq,target,mass,a=b
        n=net
        h=n(x,seq,a).reshape(-1,6656)
        z=lin(h,head.W)+F.linear(F.linear(h,n.U),n.V)
        val,idx=z.topk(16,1)
        off=(a[:,None]+head.cols).reshape(-1)
        ids=seq[off]
        state=head.rel[ids]
        prev=head.prev[ids].float()+n.entry[state.clamp_max(len(head.v)-1)]*(state<len(head.v))[:,None]
        g=F.linear(h,head.g+n.query)*prev
        nxt=(head.nxt.float()+n.exit).bfloat16()
        pair=lin(g,nxt)
        yi=head.rel[target[off].long()]
        prob=mass[off]
        p=prob*(yi<len(head.v))
        lp=yi.clamp_max(len(head.v)-1)
        y=((idx[:,:,None]==yi[:,None,:])*prob[:,None,:]).sum(2)
        q=val+pair.gather(1,idx)
        prob,order=F.softmax(q,1).sort(1,descending=True)
        p=y.gather(1,order)
        prefix=(head.v[idx]==seq[off+1,None]).any(1).float()
        top=mass[off].amax(1)
        results.append(torch.cat((prob,p,prefix[:,None],top[:,None]),1).reshape(-1,7,34).cpu().numpy())
    a=np.concatenate(results,0)
    print('anchors',len(a))
    p=a[:,:,16:32]
    usable=(p>=.008)&(p>=.05*a[:,:,33:34])
    # A candidate is useful if the target selects it, or it is viable for the
    # speed-oriented verifier and no earlier child has secured that continuation.
    cost=np.log(np.maximum(1.,a[:,:,33:34]/np.maximum(p,.00001)))
    extra=np.maximum(0,(.85-.14*cost))*(usable-p)
    residual=np.clip(1-np.cumsum(usable,2)+usable,0,1)
    value=p+.85*extra*residual
    prefix=np.concatenate([np.ones((len(a),1)),a[:,:-1,32].cumprod(1)],axis=1)
    edges=np.array([.012,.025,.042,.061,.085,.11,.14,.18,.23,.29,.36,.44,.54,.65,.77,.87,.94,.98])
    bins=np.searchsorted(edges,a[:,:,:16])
    rows=[];counts=[]
    for group in [[0],[1],[2,3],[4,5,6]]:
        for r in [0,1,2]:
            sl=slice(r,16 if r==2 else r+1)
            sel=bins[:,group,sl];mask=prefix[:,group,None]*np.ones_like(sel)
            add=lambda x:np.bincount(sel.ravel(),weights=x.ravel(),minlength=len(edges)+1)
            n=add(mask);y=add(mask*value[:,group,sl])
            mean=.5*(np.r_[0,edges]+np.r_[edges,1.])
            prior=mean**(.70 if r==0 else 1.01)
            # Shrink small bins. A smoothed isotonic fit for confidence.
            w=n+45.
            pred=(y+45.*prior)/w
            blocks=[]
            for j in range(len(pred)):
                blocks.append((j,j,pred[j],w[j]))
                while len(blocks)>1 and blocks[-2][2]>blocks[-1][2]:
                    _,e,q0,w0=blocks.pop()
                    b,_,q1,w1=blocks.pop()
                    blocks.append((b,e,(q0*w0+q1*w1)/(w0+w1),w0+w1))
            for b,e,v,_ in blocks:pred[b:e+1]=v
            print(group[0],r,np.round(pred[::3],3))
            rows.append(pred.tolist());counts.append(n.tolist())
    persist(HOME/('tiny.json'if tiny else 'calibration.json'),dict(run=run,n=len(a),items=len(results),edges=edges.tolist(),rows=rows,observations=counts))
    print('done',run,len(results),len(a),round(time.time()-start_time,2),flush=True)
if __name__=='__main__':calibrate()
