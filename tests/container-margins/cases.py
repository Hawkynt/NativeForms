"""Writes the containers Program.cs measures: hand-picked ones first, then seeded random ones."""
import random

PICKED = """
flow size=300x100 | button size=75x23 | button size=75x23 | button size=75x23
flow size=170x100 | button size=75x23 | button size=75x23 | button size=75x23
flow size=300x100 | label size=60x20 | button size=75x23 | scroll size=80x17 | text size=50x30
flow size=300x100 | button size=75x23 margin=0 | button size=75x23 margin=6 | button size=75x23
flow size=300x100 dir=RightToLeft | button size=75x23 | label size=60x20
flow size=100x200 dir=TopDown | button size=75x23 | label size=60x20 | scroll size=80x17
flow size=100x200 dir=BottomUp | button size=75x23 | label size=60x20
flow size=300x100 autosize | button size=75x23 | button size=75x23
flow size=300x100 pad=5 autosize | button size=75x23 | label size=60x20 break | button size=75x23
panel size=200x100 autosize | button at=10x10 size=75x23
panel size=200x100 autosize pad=4 | button at=10x10 size=75x23 | label at=5x60 size=60x20
panel size=200x100 autosize | button at=10x10 size=75x23 margin=0
panel size=200x100 autosize | button size=75x23 dock=Top | button at=10x30 size=60x20
user size=200x100 autosize | button at=10x10 size=75x23 | scroll at=5x50 size=80x17
group size=200x100 | button size=75x23 dock=Fill
group size=200x100 | button size=75x23 dock=Top | button size=75x23 dock=Left | button size=40x20 dock=Right
group size=200x100 pad=0 | button size=75x23 dock=Left
group size=200x100 pad=1 | button size=75x23 dock=Left
group size=200x100 pad=10 | button size=75x23 dock=Fill
"""

random.seed(1139)


def pair(low, high):
    return f"{random.randint(low, high)}x{random.randint(low, high)}"


def case():
    kind = random.choice(["flow"] * 4 + ["panel", "user", "group"])
    head = [kind, f"size={random.randint(60, 320)}x{random.randint(50, 240)}"]
    # An auto-sized group box counts its caption twice in Windows Forms, whose height is the font's: not told here.
    if kind != "group" and random.random() < .4 or kind in ("panel", "user"):
        head.append("autosize")
    if random.random() < .3:
        head.append(f"pad={random.randint(0, 12)}")
    if kind == "flow":
        head.append("dir=" + random.choice(["LeftToRight", "LeftToRight", "RightToLeft", "TopDown", "BottomUp"]))
        if random.random() < .2:
            head.append("nowrap")
    children = []
    for _ in range(random.randint(1, 6)):
        child = [random.choice(["button", "button", "label", "scroll", "text"]), "size=" + pair(18, 90)]
        if random.random() < .25:
            child.append(f"margin={random.randint(0, 9)}")
        if kind != "flow":
            child.append("dock=" + random.choice(["Top", "Bottom", "Left", "Right"]) if random.random() < .25 else "at=" + pair(0, 120))
        children.append(" ".join(child))
    return " | ".join([" ".join(head), *children])


print(PICKED.strip())
for _ in range(180):
    print(case())
