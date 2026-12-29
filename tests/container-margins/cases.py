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

# Breaks without wrapping, filling children behind docked ones, group boxes without a text, strips (#1165).
LOOKS = """
flow size=300x100 nowrap | button size=75x23 break | button size=75x23
flow size=100x200 nowrap dir=TopDown pad=5 | button size=75x23 break | button size=60x20 break | label size=60x20
panel size=200x100 | button size=75x23 dock=Top | button size=75x23 dock=Fill
panel size=200x100 | button size=75x23 dock=Fill | button size=75x23 dock=Top
panel size=200x100 pad=6 | button size=75x23 dock=Left | button size=75x23 dock=Fill | button size=40x20 dock=Bottom
panel size=200x100 | button size=75x23 dock=Fill | button size=75x23 dock=Top | button size=40x20 dock=Fill
group size=200x100 untitled | button size=75x23 dock=Fill
group size=200x100 untitled | button size=75x23 dock=Top | button size=75x23 dock=Left
group size=200x100 untitled pad=0 | button size=75x23 dock=Bottom | button size=75x23 dock=Right
tool size=300x25 | button size=23x22 | button size=40x22 | button size=23x22 right
tool size=300x25 grip | button size=23x22 | button size=40x22
tool size=300x40 pad=9,4,7,2 | button size=23x22 | button size=40x22 margin=3 | button size=23x22 right
tool size=60x300 pad=2,5,3,8 layout=VerticalStackWithOverflow | button size=23x22 | button size=40x22
tool size=120x80 pad=4 layout=Flow | button size=50x22 | button size=40x22 margin=3 | button size=50x22
tool size=100x25 pad=6,0,10,0 | button size=50x22 | button size=50x22 | button size=20x22
menu size=300x24 | menu size=37x20 | menu size=60x20
menu size=300x24 pad=0 | menu size=37x20 | menu size=60x20
menu size=300x40 pad=11,3,5,7 | menu size=37x20 margin=2 | button size=60x20
status size=300x22 | label size=60x17 | label size=50x17 spring
status size=300x22 pad=0 | label size=60x17 | label size=50x17 spring
status size=300x22 nogrip | label size=60x17 spring | label size=50x17
status size=300x30 pad=9,3,20,2 | label size=60x17 margin=4 | label size=50x17 spring | label size=30x17 spring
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


def sides():
    return "pad=" + ",".join(str(random.randint(0, 12)) for _ in range(4))


def docked():
    head = [random.choice(["panel", "group", "group"]), "size=" + pair(120, 300)]
    if head[0] == "group" and random.random() < .5:
        head.append("untitled")
    if random.random() < .4:
        head.append(sides())
    children = [f"button size={pair(18, 40)} dock={random.choice(['Fill', 'Fill', 'Top', 'Bottom', 'Left', 'Right'])}" for _ in range(random.randint(2, 5))]
    return " | ".join([" ".join(head), *children])


def strip():
    kind = random.choice(["tool", "menu", "status"])
    head = [kind, f"size={random.randint(260, 500)}x{random.randint(24, 60)}"]
    if random.random() < .7:
        head.append(sides())
    if kind == "status" and random.random() < .4:
        head.append("nogrip")
    items = []
    for _ in range(random.randint(1, 5)):
        item = [{"tool": "button", "menu": "menu", "status": "label"}[kind] if random.random() < .7 else random.choice(["button", "menu", "label"]), "size=" + f"{random.randint(16, 50)}x{random.randint(16, 24)}"]
        if random.random() < .3:
            item.append("margin=" + ",".join(str(random.randint(0, 5)) for _ in range(4)))
        if kind == "tool" and random.random() < .25:
            item.append("right")
        if kind == "status" and item[0] == "label" and random.random() < .4:
            item.append("spring")
        items.append(" ".join(item))
    return " | ".join([" ".join(head), *items])


print(PICKED.strip())
for _ in range(180):
    print(case())
print(LOOKS.strip())
for _ in range(60):
    print(docked())
for _ in range(120):
    print(strip())
