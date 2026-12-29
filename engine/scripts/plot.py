"""Exact graphs for study pages, as SVG that follows the page's light and dark colours.

    python -I -X utf8 plot.py figure.json [more.json]     prints the HTML of each figure

{"caption": "one short Hebrew sentence saying what to notice",
 "panels": [{"title": "short Hebrew or $math$", "x": [0, 6], "y": [-1, 3], "xlabel": "t", "ylabel": "y",
   "curves": [{"expr": "exp(-x)*cos(3*x)", "from": 0, "to": 6, "color": "accent|must|warn|exam|muted", "dash": false, "label": "y1"}],
   "points": [{"x": 0, "y": 1, "label": "(0,1)", "open": false}], "vlines": [{"x": 2, "label": "c"}], "arrows": [{"x": 2, "y": 1}]}]}

1-3 panels. "xt" and "yt" (expressions in t) instead of "expr" draw a path. Labels: Latin letters and digits only."""
import json, math, html, re, sys
from math import exp,sin,cos,tan,log,sqrt,pi,atan,sinh,cosh
env=dict(exp=exp,sin=sin,cos=cos,tan=tan,log=log,sqrt=sqrt,pi=pi,atan=atan,arctan=atan,sinh=sinh,cosh=cosh,abs=abs,factorial=math.factorial,min=min,max=max,__builtins__={},sum=sum,range=range)
COL=dict(accent='var(--accent)',must='var(--must)',warn='var(--warn)',exam='var(--exam)',muted='var(--muted)')
def ev(e,**k): return float(eval(e,{**env,**k}))
def esc(s): return html.escape(str(s).replace('$',''))
def nice(a,b):
    span=b-a; s=10**math.floor(math.log10(span/4)); 
    for m in (1,2,5,10):
        if span/(s*m)<=6: s*=m;break
    k=math.ceil(a/s-1e-9); out=[]
    while k*s<=b+1e-9: out.append(round(k*s,10)); k+=1
    return out
def panel(p):
    W,H,L,B,T,R=360,250,30,24,16,16; x0,x1=p['x'];y0,y1=p['y']
    X=lambda x:L+(x-x0)/(x1-x0)*(W-L-R); Y=lambda y:H-B-(y-y0)/(y1-y0)*(H-B-T)
    o=[]; ax=min(max(0,y0),y1); ay=min(max(0,x0),x1)
    o.append(f'<g stroke="var(--muted)" stroke-width="1.2"><line x1="{L-6}" y1="{Y(ax):.1f}" x2="{W-6}" y2="{Y(ax):.1f}"/><line x1="{X(ay):.1f}" y1="{H-B+6}" x2="{X(ay):.1f}" y2="{T-8}"/></g>')
    t=lambda x,y,s,c='var(--muted)',a='middle',z=12:o.append(f'<text x="{x:.1f}" y="{y:.1f}" text-anchor="{a}" font-size="{z}" fill="{c}">{esc(s)}</text>')
    if p.get('ticks',True):
        f=lambda v:('%g'%v).replace('-','−')
        for v in nice(x0,x1):
            if abs(v)>1e-9 and abs(X(v)-(W-6))>14: o.append(f'<line x1="{X(v):.1f}" x2="{X(v):.1f}" y1="{Y(ax)-3:.1f}" y2="{Y(ax)+3:.1f}" stroke="var(--muted)"/>'); t(X(v),Y(ax)+16,f(v),z=11)
        for v in nice(y0,y1):
            if abs(v)>1e-9 and Y(v)>T+4: o.append(f'<line x1="{X(ay)-3:.1f}" x2="{X(ay)+3:.1f}" y1="{Y(v):.1f}" y2="{Y(v):.1f}" stroke="var(--muted)"/>'); t(X(ay)-7,Y(v)+4,f(v),a='end',z=11)
    t(W-4,Y(ax)-7,p.get('xlabel','x'),a='end',z=13); t(X(ay)+8,T-1,p.get('ylabel','y'),a='start',z=13)
    for v in p.get('vlines',[]):
        o.append(f'<line x1="{X(v["x"]):.1f}" x2="{X(v["x"]):.1f}" y1="{T}" y2="{H-B}" stroke="var(--muted)" stroke-dasharray="4 4"/>')
        if v.get('label'): t(X(v['x'])+5,T+10,v['label'],a='start')
    for c in p.get('curves',[]):
        par='xt' in c; a,b=c.get('from',x0),c.get('to',x1); N=400; segs=[];cur=[];last=None
        a=ev(str(a));b=ev(str(b))
        for i in range(N+1):
            s=a+(b-a)*i/N
            try:
                x,y=(ev(c['xt'],t=s,x=s),ev(c['yt'],t=s,x=s)) if par else (s,ev(c['expr'],x=s,t=s))
            except Exception: x=None
            ok=x is not None and x0-1e-6<=x<=x1+1e-6 and y0-1e-6<=y<=y1+1e-6
            jump=ok and last and not par and abs(y-last[1])>(y1-y0)*.12 and abs(y-last[1])/(abs(b-a)/N)>60
            if (not ok or jump) and cur: segs.append(cur);cur=[]
            if ok: cur.append((X(x),Y(y)));last=(x,y)
            else: last=None
        if cur: segs.append(cur)
        col=COL.get(c.get('color','accent'),'var(--accent)')
        assert segs,('empty curve',c)
        for g in segs:
            keep=[q for i,q in enumerate(g) if i%2==0 or i==len(g)-1]
            o.append(f'<polyline fill="none" stroke="{col}" stroke-width="2.6" stroke-linejoin="round" stroke-linecap="round"'+(' stroke-dasharray="6 6"' if c.get('dash') else '')+' points="'+' '.join(f'{x:.1f},{y:.1f}' for x,y in keep)+'"/>')
        if par and c.get('arrow',True):
            g=max(segs,key=len);i=len(g)//2;q,r=g[max(i-3,0)],g[min(i+3,len(g)-1)];an=math.degrees(math.atan2(r[1]-q[1],r[0]-q[0]))
            if abs(r[0]-q[0])+abs(r[1]-q[1])>.5:o.append(f'<path d="M-6,-5 L6,0 L-6,5 Z" fill="{col}" transform="translate({g[i][0]:.1f},{g[i][1]:.1f}) rotate({an:.0f})"/>')
        if c.get('label'):
            g=max(segs,key=len); q=g[int(len(g)*c.get('at',.93)) if len(g)>1 else 0]; qx=min(q[0],W-30); t(qx,max(q[1]-9,T+6),c['label'],col,z=13)
    for a in p.get('arrows',[]):
        x,y=X(a['x']),Y(a['y']);b=Y(ax); o.append(f'<line x1="{x:.1f}" x2="{x:.1f}" y1="{b:.1f}" y2="{y+8:.1f}" stroke="var(--warn)" stroke-width="3"/><path d="M{x-6:.1f},{y+10:.1f} L{x:.1f},{y:.1f} L{x+6:.1f},{y+10:.1f} Z" fill="var(--warn)"/>')
        if a.get('label'): t(x+10,y+10,a['label'],'var(--warn)','start')
    for q in p.get('points',[]):
        o.append(f'<circle cx="{X(q["x"]):.1f}" cy="{Y(q["y"]):.1f}" r="4.5" fill="{"var(--surface)" if q.get("open") else "var(--warn)"}" stroke="var(--warn)" stroke-width="2"/>')
        if q.get('label'): t(X(q['x'])+9,Y(q['y'])-9,q['label'],'var(--text)','start')
    return W,H,''.join(o)
def render(path):
    d=json.load(open(path,encoding='utf-8-sig')); figs=[]
    ps=d['panels']
    for p in ps:
        W,H,s=panel(p); ti=p.get('title','')
        figs.append(f'<figure data-visual="plot">'+(f'<p class="figtitle">{ti}</p>' if ti else '')+f'<svg viewBox="0 0 {W} {H}" role="img" aria-label="{html.escape(re.sub("[$]","",ti or d["caption"]))}" style="direction:ltr">{s}</svg></figure>')
    return f'<div class="figset"><div class="figrow n{len(ps)}">{"".join(figs)}</div><p class="figcap">{d["caption"]}</p></div>'


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    for path in sys.argv[1:]:
        print(render(path))
