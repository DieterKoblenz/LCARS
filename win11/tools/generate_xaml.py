"""
Generates the WPF panels of the Windows 11 app from the original WinForms
designer files, so every screen keeps the exact positions, sizes, fonts,
colours and corner curves of the original Gluon/LCARS software.

    python3 win11/tools/generate_xaml.py

Writes win11/src/LcarsHome/Panels/<Name>.xaml and Panels/Generated/<Name>.Timers.g.cs.
The hand-written logic lives next to them in <Name>.xaml.cs.
"""
import re
import os
import sys
from xml.sax.saxutils import quoteattr


def xaml_value(v):
    # A value starting with { would be read as a markup extension; {} escapes it.
    s = str(v)
    return '{}' + s if s.startswith('{') else s

sys.path.insert(0, os.path.dirname(__file__))
from designer_parser import parse, point, padding, font, enum, string, floatv, boolv  # noqa: E402

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
SRC = os.path.join(REPO, 'Source')
OUT = os.path.join(REPO, 'win11', 'src', 'LcarsHome', 'Panels')

# (designer file, class name, root font, is full-screen panel)
PANELS = [
    ('Main/OverviewDisplayPanel', 'OverviewDisplayPanel', ('Impact', 24.0, False), True),
    ('Main/OverviewTechPanel1', 'OverviewTechPanel1', ('Impact', 24.0, False), True),
    ('Network/NetPingTechPanel', 'NetPingTechPanel', ('Impact', 24.0, False), True),
    ('Main/AccessDisplayPanel', 'AccessDisplayPanel', ('Impact', 24.0, False), True),
    ('Main/ErrorDisplayPanel', 'ErrorDisplayPanel', ('Impact', 24.0, False), True),
    ('Agenda/AgendaDisplayPanel', 'AgendaDisplayPanel', ('Impact', 24.0, False), True),
    ('Agenda/AgendaDayDisplay', 'AgendaDayDisplay', None, False),
    ('Agenda/AgendaEditDisplayPanel', 'AgendaEditDisplayPanel', ('Impact', 24.0, False), True),
    ('Agenda/AgendaItemDisplayPanel', 'AgendaItemDisplayPanel', ('Impact', 24.0, False), True),
    ('Notes/NotesDisplayPanel', 'NotesDisplayPanel', ('Impact', 24.0, False), True),
    ('Groceries/GroceriesDisplayPanel', 'GroceriesDisplayPanel', ('Impact', 24.0, False), True),
    ('Groceries/AddGroceriesDisplayPanel', 'AddGroceriesDisplayPanel', ('Impact', 24.0, False), True),
    ('Environment/BuienradarDisplayPanel', 'BuienradarDisplayPanel', ('Impact', 24.0, False), True),
    ('Controls/DisplayKeyboard', 'DisplayKeyboard', None, False),
    ('Environment/TreintijdenDisplayPanel', 'TreintijdenDisplayPanel', ('Impact', 24.0, False), True),
    ('Multimedia/InternetDisplayPanel', 'InternetDisplayPanel', ('Impact', 24.0, False), True),
    ('Multimedia/MediaPlayerDisplayPanel', 'MediaPlayerDisplayPanel', ('Impact', 24.0, False), True),
    ('Multimedia/LibraryBrowserDisplayPanel', 'LibraryBrowserDisplayPanel', ('Impact', 24.0, False), True),
    ('Multimedia/LibrarySearchDisplayPanel', 'LibrarySearchDisplayPanel', ('Impact', 24.0, False), True),
    ('Multimedia/PlaylistsDisplayPanel', 'PlaylistsDisplayPanel', ('Impact', 24.0, False), True),
    ('Obex/ObexTransferDisplayPanel', 'ObexTransferDisplayPanel', ('Impact', 24.0, False), True),
]

GLUON_TYPES = {
    'DisplayButton': 'g:DisplayButton',
    'DisplayLabel': 'g:DisplayLabel',
    'DisplayBar': 'g:DisplayBar',
    'DisplayFrame': 'g:DisplayFrame',
    'DisplayTextBox': 'g:DisplayTextBox',
    'TextBox': 'g:DisplayTextBox',
    'AxWindowsMediaPlayer': 'g:MediaHost',
    'DisplayCorner': 'g:DisplayCorner',
    'DisplayArrow': 'g:DisplayArrow',
    'DisplayPictureBox': 'g:DisplayPictureBox',
    'DisplayProgressBar': 'g:DisplayProgressBar',
    'PictureBox': 'g:DisplayPictureBox',
    'Panel': 'g:DisplayFrame',
    'AgendaDayDisplay': 'p:AgendaDayDisplay',
    'DisplayKeyboard': 'p:DisplayKeyboard',
}

# WinForms event -> WPF event name on our controls
EVENTS = {
    'Click': 'Click',
    'MouseDown': 'GMouseDown',
    'MouseUp': 'GMouseUp',
    'MouseMove': 'GMouseMove',
    'ViewClicked': 'ViewClicked',
    'AddClicked': 'AddClicked',
    'DoubleClick': 'DoubleClick',
    'PlayStateChange': 'PlayStateChange',
}
TEXTBOX_EVENTS = {
    'Enter': 'GotFocus',
    'MouseUp': 'PreviewMouseUp',
    'KeyUp': 'KeyUp',
    'KeyDown': 'KeyDown',
    'TextChanged': 'TextChanged',
}

COLOR_PROPS = ('ColorNormal', 'ColorText', 'ColorBackground')
CORNERS = ('LeftTop', 'RightTop', 'RightBottom', 'LeftBottom')


def fmt(v):
    s = ('%f' % v).rstrip('0').rstrip('.')
    return s or '0'


def attrs_for(c, inherited_font, root_size):
    a = [('x:Name', c.name)]
    x, y = point(c.get('Location'))
    w, h = point(c.get('Size'))
    dock = enum(c.get('Dock'))
    if dock == 'Fill' and root_size:
        x, y, (w, h) = 0, 0, root_size
    a += [('Canvas.Left', x), ('Canvas.Top', y), ('Width', w), ('Height', h)]
    if c.get('TabIndex'):
        a.append(('TabIndex', c.get('TabIndex')))
    if not boolv(c.get('Visible'), True):
        a.append(('Visible', 'False'))

    is_textbox = c.type in ('DisplayTextBox', 'TextBox')
    f = font(c.get('Font')) or inherited_font
    if f and (c.type not in ('DisplayBar', 'DisplayFrame', 'Panel', 'DisplayCorner', 'DisplayArrow',
                             'DisplayPictureBox', 'PictureBox', 'AxWindowsMediaPlayer')):
        a += [('FontName', f[0]), ('FontPt', fmt(f[1]))]
        if f[2]:
            a.append(('FontBold', 'True'))

    text = string(c.get('Text'))
    if text is not None and c.type not in ('AgendaDayDisplay', 'DisplayKeyboard'):
        a.append(('Text', text))
    tag = string(c.get('Tag'))
    if tag is not None:
        a.append(('Tag', tag))
    if c.get('TextAlign') and not is_textbox:
        a.append(('TextAlign', enum(c.get('TextAlign'))))
    if c.get('Padding') and c.type in ('DisplayButton', 'DisplayLabel'):
        a.append(('TextPadding', ','.join(str(v) for v in padding(c.get('Padding')))))
    if c.get('Margin') and c.type == 'DisplayLabel':
        a.append(('MarginWF', ','.join(str(v) for v in padding(c.get('Margin')))))
    for p in COLOR_PROPS:
        if c.get(p):
            a.append((p, enum(c.get(p))))
    if c.type == 'DisplayArrow':
        if c.get('Color'):
            a.append(('ArrowColor', enum(c.get('Color'))))
        if c.get('Direction'):
            a.append(('Direction', c.get('Direction')))
    if c.type in ('DisplayButton', 'DisplayBar', 'DisplayProgressBar'):
        for corner in CORNERS:
            img = enum(c.get('Image' + corner))
            if img and img != 'None':
                a.append(('Image' + corner, img))
                a.append(('Scale' + corner, fmt(floatv(c.get('Scale' + corner)))))
        if c.get('ScaleFixedWidth'):
            a.append(('ScaleFixedWidth', 'True' if boolv(c.get('ScaleFixedWidth')) else 'False'))
    if c.type == 'DisplayButton':
        if c.get('Enabled') and not boolv(c.get('Enabled'), True):
            a.append(('Enabled', 'False'))
        if c.get('Clickable') and not boolv(c.get('Clickable'), True):
            a.append(('Clickable', 'False'))
        if boolv(c.get('InverseFlash')):
            a.append(('InverseFlash', 'True'))
    if c.type == 'DisplayBar' and c.get('BlockMouseInput') and not boolv(c.get('BlockMouseInput'), True):
        a.append(('BlockMouseInput', 'False'))
    if 'ClickSound' in c.props and not is_textbox:
        cs = string(c.get('ClickSound'))
        a.append(('ClickSound', cs or ''))
    if c.get('FocusControl') and c.get('FocusControl') != 'null':
        a.append(('FocusControlName', c.get('FocusControl').split('.')[-1]))
    if c.type in ('DisplayButton', 'DisplayLabel'):
        if boolv(c.get('AutoEllipsis')):
            a.append(('AutoEllipsis', 'True'))
        if c.get('UseMnemonic') and not boolv(c.get('UseMnemonic'), True):
            a.append(('UseMnemonic', 'False'))
    if c.type == 'DisplayLabel':
        if boolv(c.get('AutoSize')):
            a.append(('AutoSize', 'True'))
        if boolv(c.get('AutoSizeHeight')):
            a.append(('AutoSizeHeight', 'True'))
        if c.get('MaximumHeight') and c.get('MaximumHeight') != '0':
            a.append(('MaximumHeight', c.get('MaximumHeight')))
    if c.type == 'DisplayCorner':
        if boolv(c.get('FlipX')):
            a.append(('FlipX', 'True'))
        if boolv(c.get('FlipY')):
            a.append(('FlipY', 'True'))
    if is_textbox and boolv(c.get('Multiline')):
        a.append(('Multiline', 'True'))
    if c.type in ('DisplayPictureBox', 'PictureBox') and c.get('SizeMode'):
        a.append(('SizeMode', enum(c.get('SizeMode'))))
    if c.type in ('DisplayPictureBox', 'PictureBox') and c.get('Image'):
        m = re.search(r'Properties\.Resources\.(\w+)', c.get('Image'))
        if m:
            a.append(('Image', '/Resources/' + m.group(1) + '.png'))
    if c.get('Anchor'):
        anchors = [s for s in ('Top', 'Bottom', 'Left', 'Right') if 'AnchorStyles.' + s in c.get('Anchor')]
        a.append(('Anchor', ','.join(anchors)))

    events = TEXTBOX_EVENTS if is_textbox else EVENTS
    for ev, handler in c.events.items():
        if ev not in events:
            raise SystemExit(f'Unmapped event {c.type}.{ev} on {c.name}')
        a.append((events[ev], handler))
    return a, f


def emit(c, inherited_font, indent, lines, timers):
    if c.type == 'Timer':
        timers.append(c)
        return
    if c.type == 'RemoteServiceControl':
        return  # not visual: the web remote service is wired up in code
    if c.type not in GLUON_TYPES:
        raise SystemExit(f'Unsupported control type {c.type} ({c.name})')
    tag = GLUON_TYPES[c.type]
    size = point(c.get('Size'))
    a, f = attrs_for(c, inherited_font, None)
    attr = ' '.join(f'{k}={quoteattr(xaml_value(v))}' for k, v in a)
    children = [ch for ch in c.children if ch.type != 'Timer']
    if not children or c.type in ('AgendaDayDisplay', 'DisplayKeyboard'):
        lines.append(f'{indent}<{tag} {attr} />')
        return
    lines.append(f'{indent}<{tag} {attr}>')
    # WinForms: the first control added is on top, so emit in reverse.
    for ch in reversed(children):
        if enum(ch.get('Dock')) == 'Fill':
            ch.props['Location'] = '(0, 0)'
            ch.props['Size'] = f'({size[0]}, {size[1]})'
        emit(ch, f, indent + '    ', lines, timers)
    lines.append(f'{indent}</{tag}>')


def generate(rel, cls, root_font, is_panel):
    root, ctls = parse(os.path.join(SRC, rel + '.Designer.cs'))
    timers = [c for c in ctls.values() if c.type == 'Timer']
    rf = font(root.props.get('Font')) or root_font or ('Impact', 24.0, False)
    w, h = point(root.props.get('Size', '(1280, 1024)'))
    base = 'g:DisplayPanel' if is_panel else 'g:DisplayUserControl'
    lines = [
        f'<!-- Generated by win11/tools/generate_xaml.py from Source/{rel}.Designer.cs. Do not edit by hand. -->',
        f'<{base} x:Class="LcarsHome.Panels.{cls}"',
        '    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"',
        '    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"',
        '    xmlns:g="clr-namespace:LcarsHome.Gluon"',
        '    xmlns:p="clr-namespace:LcarsHome.Panels"',
        f'    Width="{w}" Height="{h}" FontName="{rf[0]}" FontPt="{fmt(rf[1])}"',
    ]
    if root.props.get('AnimationEndSound'):
        lines.append(f'    AnimationEndSound={quoteattr(string(root.props["AnimationEndSound"]) or "")}')
    lines[-1] += '>'
    for ch in reversed(root.children):
        emit(ch, rf, '    ', lines, [])
    lines.append(f'</{base}>')

    os.makedirs(os.path.join(OUT, 'Generated'), exist_ok=True)
    with open(os.path.join(OUT, cls + '.xaml'), 'w', encoding='utf-8', newline='\r\n') as fh:
        fh.write('\n'.join(lines) + '\n')

    cs = [
        f'// Generated by win11/tools/generate_xaml.py from Source/{rel}.Designer.cs. Do not edit by hand.',
        'using LcarsHome.Gluon;',
        '',
        'namespace LcarsHome.Panels;',
        '',
        f'public partial class {cls}',
        '{',
    ]
    for t in timers:
        cs.append(f'    private GTimer {t.name} = null!;')
    cs += ['', '    /// <summary>Loads the XAML layout and creates the timers from the original designer file.</summary>',
           '    private void InitializeGluon()', '    {', '        InitializeComponent();']
    for t in timers:
        interval = t.get('Interval') or '100'
        enabled = boolv(t.get('Enabled'))
        cs.append(f'        {t.name} = new GTimer({interval});')
        if 'Tick' in t.events:
            cs.append(f'        {t.name}.Tick += {t.events["Tick"]};')
        if enabled:
            cs.append(f'        {t.name}.Start();')
    cs += ['    }', '}']
    with open(os.path.join(OUT, 'Generated', cls + '.Timers.g.cs'), 'w', encoding='utf-8', newline='\r\n') as fh:
        fh.write('\n'.join(cs) + '\n')
    return len(ctls)


if __name__ == '__main__':
    for rel, cls, rf, is_panel in PANELS:
        n = generate(rel, cls, rf, is_panel)
        print(f'{cls}: {n} controls')
