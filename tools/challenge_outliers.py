"""Outlier pass over the shipped monster balance (2026-12-19), with combos read the way they play.

The 1.4.6 combos (tier 2 and 3 basics chain into finishers) came after the last full balance run
(tools/challenge_goals.py, 2026-11-12), and the challenge model then rated a combo by its best single step, as if a
step could be repeated on its own short cooldown. tools/challenge_model/power.py now rates a combo by the whole chain.
A full rerun of challenge_goals.py would move most goals and many monsters, partly on kits the model can't read
(attacks whose damage comes from shared effects read as zero, so some Jinx monsters look far too weak), so this pass
only touches clear outliers whose kits read fully:

  - a monster a solid player takes past 85% of its goal gets one more goal level (up to its tier's top, 8 for tier 2,
    12 for finals); if still past 85%, its strength factor comes down until he reaches 75%;
  - a monster he can't take to 45% (read fully) gets its factor raised until he reaches 50%.

    python3 tools/challenge_outliers.py            # prints what it would change
    python3 tools/challenge_outliers.py --write    # writes the two generated files
Needs build/chal (tools/challenge_model/vanilla.py, modx.py).
"""
import sys, re, math, statistics as st
WRITE = '--write' in sys.argv
sys.argv=['x']
import os
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
os.chdir(ROOT)
sys.path.insert(0,'tools'); sys.path.insert(0,'tools/challenge_model')
import challenge_goals as G, challenge_sim as CS, power as PW
def parse(t): return dict((k,float(v)) for k,v in re.findall(r'\{ "(\w+)", ([\d.]+)f? \}', t))
goals=parse(open('src/CrawlFurther/Monsters/ChallengeGoalsGenerated.cs').read())
fac=parse(open('src/CrawlFurther/Monsters/MonsterBalanceGenerated.cs').read())
defs={m["id"]:m for m in PW.M}
HI, LO = 0.85, 0.45
res=[]
newgoal={}
for i,x in enumerate(PW.mod_rows()):
    m=defs[x["name"]]; mid=x["name"]
    if m["evolveCost"] is None or x["hp"]<=0 or mid not in goals: continue
    key=G.cost_key(m["evolveCost"])
    full = all(a["dmg"]>0 or a.get("linger",0)>0 for a in m["attacks"]) and len(m["attacks"])>0
    p0=CS.K[key]*G.strength(x,m)
    k0=fac.get(mid,1.0); seed=900+i
    f,_=G.ref_share(p0*k0,x["windup"],goals[mid],seed,n=1500)
    if (f>HI) or (f<LO and full):
        cap = 8 if key == 2.5 else 12 if key == 4 else 5
        if f > HI and goals[mid] < cap:
            goals[mid] += 1
            f,_=G.ref_share(p0*k0,x["windup"],goals[mid],seed,n=1500)
            newgoal[mid]=goals[mid]
        if not ((f>HI) or (f<LO and full)):
            res.append((mid,f,k0,k0,full)); continue
        want = 0.75 if f>HI else 0.5
        lo,hi=(k0,k0*3) if f<want else (k0/3,k0)
        for _ in range(16):
            mm=math.sqrt(lo*hi)
            if G.ref_share(p0*mm,x["windup"],goals[mid],seed,n=1500)[0]<want: lo=mm
            else: hi=mm
        k=round(math.sqrt(lo*hi),2)
        res.append((mid,f,k0,k,full))
for r in res: print("%-20s share %3.0f%%  factor %.2f -> %.2f  goal %s"%(r[0],100*r[1],r[2],r[3],newgoal.get(r[0],'=')))
if WRITE:
    for f, upd in (('src/CrawlFurther/Monsters/MonsterBalanceGenerated.cs', {r[0]: r[3] for r in res if r[3] != r[2]}),
                   ('src/CrawlFurther/Monsters/ChallengeGoalsGenerated.cs', newgoal)):
        t = open(f).read()
        for mid, v in upd.items():
            fmt = '{ "%s", %.2ff },' % (mid, v) if 'Balance' in f else '{ "%s", %d },' % (mid, v)
            pat = re.compile(r'\{ "%s", [\d.]+f? \},' % mid)
            if pat.search(t):
                t = pat.sub(fmt, t)
            else:
                # a monster with no factor yet: into the list in name order
                lines = t.split("\n")
                rows = [i for i, l in enumerate(lines) if l.strip().startswith('{ "')]
                at = next((i for i in rows if re.search(r'"(\w+)"', lines[i]).group(1) > mid), rows[-1] + 1)
                lines.insert(at, "            " + fmt)
                t = "\n".join(lines)
        open(f, "w").write(t)
    print("written")
