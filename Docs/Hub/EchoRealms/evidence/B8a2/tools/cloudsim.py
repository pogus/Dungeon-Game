import numpy as np
def frac(x): return x-np.floor(x)
def Hash(p):
    p=frac(p*np.array([123.34,456.21])); s=(p*(p+45.32)).sum(-1,keepdims=True); p=p+s; return frac(p[...,0]*p[...,1])
def Noise(p):
    i=np.floor(p); f=frac(p); u=f*f*(3-2*f)
    a=Hash(i); b=Hash(i+[1,0]); c=Hash(i+[0,1]); d=Hash(i+[1,1])
    return (a+(b-a)*u[...,0])*(1-u[...,1])+(c+(d-c)*u[...,0])*u[...,1]
def Fbm(p):
    v=0; a=.5
    for k in range(5): v=v+a*Noise(p); p=p*2.03+np.array([17.1,9.2]); a*=.5
    return v
az=np.linspace(0,2*np.pi,400); el=np.linspace(.02,.8,200)
A,E=np.meshgrid(az,el)
ray=np.stack([np.cos(E)*np.cos(A),np.sin(E),np.cos(E)*np.sin(A)],-1)
plane=ray[...,[0,2]]/np.maximum(ray[...,1:2]+.10,.05)*.42*np.array([.55,1.25])
n=Fbm(plane+[3.1,7.7]); d=Fbm(plane*2.1+[-5.3,1.9])
x=n*.8+d*.26
def ss(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
cover=ss(1-.62,1-.62+.2,x)*ss(.03,.16,ray[...,1])*(1-ss(.55,.9,ray[...,1]))
print("x mean %.3f std %.3f min %.3f max %.3f"%(x.mean(),x.std(),x.min(),x.max()))
print("cover mean %.3f  frac>0.3: %.3f"%(cover.mean(),(cover>.3).mean()))
