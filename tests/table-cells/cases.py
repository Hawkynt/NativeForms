"""Writes the layouts Program.cs measures: hand-picked ones first, then seeded random ones."""
import random

PICKED = """
size=200x100 cols=2 rows=1 | 20x10 | 20x10
size=200x100 cols=2 rows=1 cs=A,A rs=A | 20x10 | 20x10
size=200x100 cols=2 rows=2 cs=P50,P50 rs=P50,P50 | 20x10 | 20x10 | 20x10 | 20x10
size=200x100 cols=2 rows=2 cs=P50 rs=P50 | 20x10 | 20x10 | 20x10 | 20x10
size=200x100 cols=3 rows=1 cs=F40,F50 rs=F30 | 20x10 | 20x10 | 20x10
size=200x100 cols=3 rows=1 cs=F40,F50,F30 rs=F30 | 20x10 | 20x10 | 20x10 dock=Fill
size=200x100 cols=2 rows=1 cs=P50,P50 rs=P100 | 20x10 anchor=None | 20x10 anchor=BR
size=200x100 cols=2 rows=1 cs=P50,P50 rs=P100 | 20x10 dock=Fill | 20x10 anchor=LR
size=200x100 cols=2 rows=1 cs=P50,P50 rs=P100 | 20x10 dock=Top | 20x10 dock=Bottom
size=200x100 cols=2 rows=1 cs=P50,P50 rs=P100 | 20x10 dock=Left | 20x10 dock=Right
size=200x100 cols=2 rows=1 cs=P50,P50 rs=P100 | 20x10 hidden | 20x10 | 20x10
size=200x100 cols=2 rows=2 cs=A,P100 rs=A,A | 60x10 hidden | 20x10 | 30x12 | 20x10
size=200x100 cols=2 rows=1 cs=F30,F30 rs=F20 | 80x40 | 80x40 anchor=TBLR
size=200x100 cols=2 rows=2 border=1 cs=P50,P50 rs=P50,P50 | 20x10 | 20x10 dock=Fill | 20x10 anchor=BR | 20x10 anchor=None
size=200x100 cols=2 rows=2 pad=5 cs=P50,P50 rs=P50,P50 | 20x10 | 20x10 dock=Fill | 20x10 anchor=BR | 20x10 anchor=None
size=200x100 | 20x10 | 30x10 | 40x10
size=200x100 | 20x10 cell=1,0 | 30x10 cell=0,0 | 40x10 cell=0,1
size=200x100 cols=1 rows=1 | 20x10 cell=1,0 | 30x10 cell=0,3
size=200x100 cols=2 rows=2 | 20x10 cell=1,4 | 30x10
size=200x100 cols=2 rows=2 grow=AddColumns | 20x10 | 30x10 | 40x10 | 50x10 | 60x10
size=200x100 rows=2 grow=AddColumns | 20x10 | 30x10 | 40x10
size=200x100 cols=2 rows=2 grow=FixedSize | 20x10 | 30x10 cell=1,1
size=200x100 cols=3 rows=2 cs=A,A,A rs=A,A | 90x10 span=2,1 | 20x10 | 20x10 | 20x10 | 20x10
size=200x100 cols=3 rows=2 cs=A,A,P100 rs=A,A | 90x10 span=3,1 | 20x10 | 20x10 | 20x10
size=200x100 cols=2 rows=3 cs=P30,P70 rs=A,A,A | 20x60 span=1,2 | 20x10 | 20x10 | 20x10
size=100x50 cols=3 rows=1 cs=P33.3,P33.3,P33.4 rs=P100 | 60x10 | 60x10 | 60x10
size=100x50 cols=2 rows=1 cs=A,P100 rs=A | 90x10 | 60x10 dock=Fill
size=100x50 autosize cols=2 rows=1 cs=A,A rs=A | 90x10 | 60x40
size=100x50 autosize cols=2 rows=1 cs=P50,P50 rs=P100 | 90x10 | 60x40
size=100x50 autosize cols=2 rows=1 border=1 pad=4 | 90x10 | 60x40 hidden
size=200x100 autosize cols=2 rows=2 cs=P50,F70 rs=A | 90x10 dock=Fill | 60x40 | 20x20
size=200x100 cols=2 rows=1 cs=A,A rs=A | 20x10 auto=40x15 | 20x10 auto=50x20 dock=Fill
"""

random.seed(1083)


def style():
    kind = random.choice("AAPPF")
    return kind + ("" if kind == "A" else str(random.choice([10, 25, 33.3, 50, 100]) if kind == "P" else random.choice([0, 15, 40, 62.5])))


def case():
    cols, rows = random.randint(1, 4), random.randint(1, 4)
    head = [f"size={random.randint(40, 320)}x{random.randint(30, 240)}"]
    if random.random() < .2:
        head.append("autosize")
    if random.random() < .9:
        head.append(f"cols={cols}")
    if random.random() < .9:
        head.append(f"rows={rows}")
    grow = random.choice(["AddRows"] * 4 + ["AddColumns"])
    if grow != "AddRows":
        head.append("grow=" + grow)
    if random.random() < .25:
        head.append("border=1")
    if random.random() < .25:
        head.append(f"pad={random.randint(1, 9)}")
    if (n := random.randint(0, cols + 1)):
        head.append("cs=" + ",".join(style() for _ in range(n)))
    if (n := random.randint(0, rows + 1)):
        head.append("rs=" + ",".join(style() for _ in range(n)))
    parts = [" ".join(head)]
    for _ in range(random.randint(1, 7)):
        child = [f"{random.randint(5, 90)}x{random.randint(5, 60)}"]
        r = random.random()
        if r < .3:
            child.append("dock=" + random.choice(["Fill", "Fill", "Top", "Bottom", "Left", "Right"]))
        elif r < .6:
            child.append("anchor=" + (("".join(c for c in "TBLR" if random.random() < .5)) or "None"))
        if random.random() < .4:
            child.append(f"margin={random.randint(0, 8)}")
        if random.random() < .35:
            child.append(f"cell={random.randint(0, cols)},{random.randint(0, rows)}")
        if random.random() < .2:
            child.append(f"span={random.randint(1, 3)},{random.randint(1, 3)}")
        if random.random() < .15:
            child.append("hidden")
        parts.append(" ".join(child))
    return " | ".join(parts)


for line in PICKED.strip().splitlines():
    print(line)
for _ in range(400):
    print(case())
