"""Checks that every event handler named in Panels/*.xaml exists with the exact signature WPF needs.

WPF binds XAML event handlers by reflection when a screen loads, so a wrong parameter type
compiles fine and only fails at runtime. Run: python3 win11/tools/check_handlers.py
"""
import glob
import os
import re
import sys

EXPECTED = {
    'Click': 'EventArgs', 'ViewClicked': 'EventArgs', 'AddClicked': 'EventArgs',
    'GMouseDown': 'MouseEventArgs', 'GMouseUp': 'MouseEventArgs', 'GMouseMove': 'MouseEventArgs',
    'GotFocus': 'RoutedEventArgs', 'PreviewMouseUp': 'System.Windows.Input.MouseButtonEventArgs',
    'KeyUp': 'KeyEventArgs', 'KeyDown': 'KeyEventArgs', 'TextChanged': 'TextChangedEventArgs',
    'DoubleClick': 'EventArgs', 'PlayStateChange': 'PlayStateChangeEventArgs',
}

panels = os.path.join(os.path.dirname(__file__), '..', 'src', 'LcarsHome', 'Panels')
errors = 0
for xaml in sorted(glob.glob(os.path.join(panels, '*.xaml'))):
    code = open(xaml + '.cs', encoding='utf-8').read()
    for event, handler in sorted(set(re.findall(r'\s(\w+)="([A-Za-z_]\w*)"', open(xaml, encoding='utf-8').read()))):
        if event not in EXPECTED:
            continue
        m = re.search(r'void\s+' + handler + r'\s*\(\s*object\s+\w+\s*,\s*([\w.]+)\s+\w+\s*\)', code)
        name = os.path.basename(xaml)
        if not m:
            print(f'{name}: {event}="{handler}" has no handler method')
            errors += 1
        elif m.group(1) != EXPECTED[event]:
            print(f'{name}: {handler} takes {m.group(1)}, {event} needs {EXPECTED[event]}')
            errors += 1
print(f'{errors} problem(s)')
sys.exit(1 if errors else 0)
