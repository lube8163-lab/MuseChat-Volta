import numpy as np
from reader import *
import os,sys,json,time
import torch
from torch.nn import functional as F
torch.set_num_threads(min(os.cpu_count(),5))
device='cuda'
main_name='Muse-Glimmer-1.5-30B-INT4-Q4_K.gguf'
HOME=Path(__file__).resolve().parent
BASE=Path(os.environ.get('GGUF_LOCATION',HOME))
MAIN=BASE/main_name
DRAFT=BASE/('dflash-'+main_name)
def cuda(a,dt=None):
    return torch.as_tensor(a,device='cuda',dtype=dt)
def norm(x,w=1.,eps=1e-5):
    return x.float()*torch.rsqrt(x.float().square().mean(-1,keepdim=True)+eps)*w
def lin(x,w):
    return F.linear(x.to(w.dtype),w).float()
def q4k(raw,dt):
    b=raw.reshape(-1,144)
    d=b[:,:4].contiguous().view(torch.float16).float()
    a=b[:,4:16]
    f=torch.cat([a[:,:4]&63,(a[:,8:]&15)|((a[:,:4]>>6)<<4)],1).float()
    o=torch.cat([a[:,4:8]&63,(a[:,8:]>>4)|((a[:,4:8]>>6)<<4)],1).float()
    c=b[:,16:].reshape(-1,4,32)
    x=torch.stack([c&15,c>>4],2).reshape(-1,8,32)
    return ((d[:,:1]*f)[:,:,None]*x-(d[:,1:]*o)[:,:,None]).to(dt)
def mat(g,key,dt=torch.bfloat16):
    shape,kind,off=g.tables[key]
    pos=g.start+off
    size=math.prod(shape)
    if kind==0:
        return cuda(np.fromfile(g.file,'<f4',count=size,offset=pos).reshape(shape[::-1]))
    if kind==30:
        return cuda(np.fromfile(g.file,'<i2',count=size,offset=pos).reshape(shape[::-1])).view(torch.bfloat16).to(dt)
    assert kind==12
    a=np.memmap(g.file,mode='c',dtype='u1',offset=pos,shape=(shape[1],shape[0]//256*144))
    z=torch.empty(shape[::-1],device='cuda',dtype=dt)
    for j in range(0,len(z),8192):
        t=slice(j,j+8192)
        z[t]=q4k(cuda(a[t]),dt).reshape(-1,shape[0])
    return z
def head_weight():
    a=cuda(np.fromfile(HOME/'head.q8','u1').reshape(-1,34))
    return (a[:,:2].contiguous().view(torch.float16).float()*a[:,2:].view(torch.int8)).view(40960,6656).bfloat16()
def examples():
    t=np.load(HOME/'tokens.npz')
    return np.split(t['ids'],np.cumsum(t['lengths'])[:-1]),t['start'],t['valid']
def persist(path,x):
    path=Path(path)
    s=path.with_suffix('.tmp')
    s.write_text(json.dumps(x,indent=1),'utf8')
    os.replace(s,path)
