from tensors import *
from torch import nn
def rope(x,pos):
    a=pos.float()[...,None,None]*freq
    lo,hi=x.chunk(2,-1)
    return torch.cat((lo*torch.cos(a)-hi*torch.sin(a),hi*torch.cos(a)+lo*torch.sin(a)),-1)
def conv(x,coeff,side,base):
    n=x.shape[0]
    v=x.view(n,8,416,16)
    f=coeff.view(n,8,2,2,416)[:,:,side]
    w=f[...,None]+base.view(2,2,416,16)[side]
    y=w[:,:,0]*v
    z=w[:,1:,1]*v[:,:7]
    return (y+F.pad(z,(0,0,0,0,1,0))).reshape(n,8,6656)
class Delta(nn.Module):
    def __init__(self,w,r=32):
        super().__init__();self.w=w
        self.a=nn.Parameter(torch.randn(r,w.shape[1],device='cuda')/math.sqrt(w.shape[1]))
        self.b=nn.Parameter(torch.zeros(w.shape[0],r,device='cuda'))
    def forward(self,x):
        return lin(x,self.w)+F.linear(F.linear(x,self.a),self.b)
    def merged(self):
        return self.w.float()+self.b@self.a
class Layer(nn.Module):
    def __init__(self,d,i):
        super().__init__()
        self.i=i
        get=lambda k:mat(d,'blk.%d.'%i+k)
        self.norms=nn.ParameterDict({k:nn.Parameter(get(k+'.weight')) for k in ('attn_norm','attn_q_norm','attn_k_norm','ffn_norm')})
        self.base=nn.ParameterDict({k:nn.Parameter(get(k+'_conv_base'))for k in ('attn','ffn')})
        self.dynamic=nn.ModuleDict({k:Delta(get(k+'_conv_proj.weight'))for k in self.base})
        self.q,self.k,self.v,self.o=[get('attn_'+k+'.weight')for k in ('q','k','v','output')]
        self.gate,self.up,self.down=[get('ffn_'+k+'.weight')for k in ('gate','up','down')]
    def forward(self,x,c,pos,cpos,visible):
        b=x.shape[0]
        a=norm(x,self.norms['attn_norm'])
        h=self.dynamic.attn(a)
        a=conv(a,h,0,self.base.attn)
        q=rope(norm(lin(a,self.q).view(b,8,32,128),self.norms['attn_q_norm']),pos)
        k=rope(norm(lin(a,self.k).view(b,8,8,128),self.norms['attn_k_norm']),pos)
        v=lin(a,self.v).view(b,8,8,128)
        kc=rope(norm(lin(c,self.k).view(-1,8,128),self.norms['attn_k_norm']),cpos)
        vc=lin(c,self.v).view(-1,8,128)
        # Use GQA directly, sharing all committed keys between blocks of the same request.
        q=q.view(b,8,8,4,128).transpose(1,2).reshape(b,8,32,128).bfloat16()
        kc=kc.transpose(0,1).bfloat16()
        vc=vc.transpose(0,1).bfloat16()
        kn=k.transpose(1,2).bfloat16()
        vn=v.transpose(1,2).bfloat16()
        qc=q.transpose(0,1).reshape(8,b*32,128)
        s=(qc@kc.transpose(1,2)).view(8,b,32,-1).transpose(0,1).float()
        s=s.masked_fill(~visible[:,None,None,:],-float('inf'))
        a=torch.cat([s,(q@kn.transpose(2,3)).float()],-1)
        u=F.softmax(a*(128**-.5),dim=-1).bfloat16()
        uc,un=u[...,:-8],u[...,-8:]
        z=(uc.transpose(0,1).reshape(8,b*32,-1)@vc).reshape(8,b,32,128).transpose(0,1).float()
        z=z+(un@vn).float()
        z=z.view(b,8,8,4,128).transpose(1,2).reshape(b,8,4096)
        x=x+conv(lin(z,self.o),h,1,self.base.attn)
        a=norm(x,self.norms['ffn_norm'])
        h=self.dynamic.ffn(a)
        a=conv(a,h,0,self.base.ffn)
        y=lin(F.silu(lin(a,self.gate))*lin(a,self.up),self.down)
        return x+conv(y,h,1,self.base.ffn)
class Network(nn.Module):
    def __init__(self,records):
        super().__init__()
        global freq
        freq=500000.**(-torch.arange(0,128,2,device='cuda')/128)
        self.embedding,self.remap=records
        d=GG(DRAFT)
        self.layers=nn.ModuleList([Layer(d,i) for i in range(5)])
        self.out=nn.Parameter(mat(d,'output_norm.weight'))
    def forward(self,c,ids,anchor):
        pos=anchor[:,None]+torch.arange(8,device='cuda')[None,:]
        cpos=torch.arange(len(c),device='cuda')
        visible=cpos[None,:]<anchor[:,None]
        tokens=torch.cat((ids[anchor,None],torch.full((len(anchor),7),201818,device='cuda')),1)
        x=self.embedding[self.remap[tokens]].float()
        for l in self.layers:x=l(x,c,pos,cpos,visible)
        return norm(x[:,1:],self.out)
