"""Spencer's playtest ledger -> a difficulty table.   python3 summarise.py
Reads spencer_playtests.csv (written by the game, PlaytestLedger.cs). One row per level DESIGN (level + name + fingerprint).
Difficulty comes from HIS play, not the bots:
  EASY       first try won using under 55% of the moves
  MEDIUM     first try won using 55-80%
  HARD       first try won using over 80%, or lost once before winning
  VERY HARD  lost twice or more, or needed continues
  UNWON      never won"""
import csv, os, statistics as st
rows=list(csv.DictReader(open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'spencer_playtests.csv'))))
groups={}
for r in rows: groups.setdefault((r['level'],r['name'],r['design']),[]).append(r)
def num(x):
    try: return float(x)
    except: return None
out=[]
for (lvl,name,fp),rs in groups.items():
    wins=[r for r in rs if r['result']=='won']; fails=[r for r in rs if r['result']!='won']; first=rs[0]
    budget=num(rs[-1]['moves_budget']); used=[num(r['moves_used']) for r in wins if num(r['moves_used']) is not None]
    conts=max(int(num(r['continues']) or 0) for r in rs)
    share=(st.median(used)/budget) if used and budget else None
    if not wins: band='UNWON'
    elif len(fails)>=2 or conts>0: band='VERY HARD'
    elif fails or (share is not None and share>0.80): band='HARD'
    elif share is None: band='?'
    elif share>=0.55: band='MEDIUM'
    else: band='EASY'
    out.append((['EASY','MEDIUM','HARD','VERY HARD','UNWON','?'].index(band),share or 9,lvl,name,len(rs),len(wins),('%d'%st.median(used)) if used else '-',('%d'%budget) if budget else '-',('%d%%'%round(share*100)) if share is not None else '-',band))
print('| level | name | tries | wins | moves used (median win) | budget | share | difficulty |'); print('|---|---|---|---|---|---|---|---|')
for o in sorted(out): print('| %s | %s | %d | %d | %s | %s | %s | %s |'%o[2:])
