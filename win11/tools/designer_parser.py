"""
Parses the WinForms *.Designer.cs files of the original Gluon software into a
control tree (type, parent, position, size, text, font, colours, corners...).

Used by generate_xaml.py so the Windows 11 app reproduces the original layouts
exactly instead of approximating them by hand.
"""
import re
from dataclasses import dataclass, field

ASSIGN = re.compile(r'^\s*this\.(\w+)\.(\w+)\s*=\s*(.*?);\s*$')
ROOT_ASSIGN = re.compile(r'^\s*this\.(\w+)\s*=\s*(.*?);\s*$')
NEW = re.compile(r'^\s*this\.(\w+)\s*=\s*new\s+([\w.]+)\(')
ADD = re.compile(r'^\s*this\.(?:(\w+)\.)?Controls\.Add\(this\.(\w+)\);')
EVENT = re.compile(r'^\s*this\.(\w+)\.(\w+)\s*\+=\s*new\s+[\w.]+\(this\.(\w+)\);')


@dataclass
class Ctl:
    name: str
    type: str
    props: dict = field(default_factory=dict)
    events: dict = field(default_factory=dict)
    children: list = field(default_factory=list)
    parent: str | None = None

    def get(self, key, default=None):
        return self.props.get(key, default)


def parse(path):
    raw = open(path, 'rb').read()
    try:
        text = raw.decode('utf-8-sig')
    except UnicodeDecodeError:
        text = raw.decode('cp1252')
    ctls: dict[str, Ctl] = {}
    root = Ctl('this', 'Root')
    # Join statements the designer wrapped over several lines (e.g. long Anchor values).
    lines = []
    for raw in text.splitlines():
        if lines and lines[-1].lstrip().startswith('this.') and not lines[-1].rstrip().endswith((';', '{', '}')):
            lines[-1] = lines[-1].rstrip() + ' ' + raw.strip()
        else:
            lines.append(raw)
    for line in lines:
        m = NEW.match(line)
        # Controls are camelCase fields; `this.Size = new Size(...)` and the like are root properties.
        if m and m.group(1) not in ctls and m.group(1)[0].islower():
            ctls[m.group(1)] = Ctl(m.group(1), m.group(2).split('.')[-1])
            continue
        m = EVENT.match(line)
        if m:
            target = ctls.get(m.group(1))
            if target:
                target.events[m.group(2)] = m.group(3)
            continue
        m = ADD.match(line)
        if m:
            parent = m.group(1) or 'this'
            child = ctls.get(m.group(2))
            if child is None:
                continue
            p = root if parent == 'this' else ctls.get(parent)
            if p is not None:
                p.children.append(child)
                child.parent = parent
            continue
        m = ASSIGN.match(line)
        if m and m.group(1) in ctls:
            ctls[m.group(1)].props[m.group(2)] = m.group(3)
            continue
        m = ROOT_ASSIGN.match(line)
        if m and not m.group(2).startswith('new ') or (m and 'Size(' in m.group(2)):
            root.props[m.group(1)] = m.group(2)
    return root, ctls


# ---- value helpers -------------------------------------------------------

def point(v):
    m = re.search(r'\((-?\d+),\s*(-?\d+)\)', v or '')
    return (int(m.group(1)), int(m.group(2))) if m else (0, 0)


def padding(v):
    if not v:
        return (0, 0, 0, 0)
    nums = [int(x) for x in re.findall(r'-?\d+', v)]
    if len(nums) == 1:
        return (nums[0],) * 4
    return tuple(nums[:4]) if len(nums) >= 4 else (0, 0, 0, 0)


def font(v):
    """Returns (family, size_pt, bold) or None."""
    if not v:
        return None
    m = re.search(r'Font\("([^"]+)",\s*([\d.]+)F', v)
    if not m:
        return None
    return (m.group(1), float(m.group(2)), 'Bold' in v)


def enum(v):
    return v.split('.')[-1] if v else None


def string(v):
    if v is None:
        return None
    # One literal, or several joined with + (the designer splits long strings).
    parts = re.findall(r'"((?:[^"\\]|\\.)*)"', v)
    if not parts or not re.fullmatch(r'\s*"(?:[^"\\]|\\.)*"(?:\s*\+\s*"(?:[^"\\]|\\.)*")*\s*', v):
        return None
    s = ''.join(parts)
    return _unescape(s)


def _unescape(s):
    return re.sub(r'\\(u[0-9a-fA-F]{4}|.)', lambda m: chr(int(m.group(1)[1:], 16)) if m.group(1)[0] == 'u' and len(m.group(1)) == 5 else {'n': '\n', 'r': '\r', 't': '\t', '"': '"', '\\': '\\', '0': '\0'}.get(m.group(1), m.group(1)), s)


def floatv(v, default=0.25):
    if not v:
        return default
    return float(v.rstrip('F'))


def boolv(v, default=False):
    if v is None:
        return default
    return v.strip() == 'true'
