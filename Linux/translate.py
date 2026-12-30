"""Translates KillerBench's WPF XAML into Linux/gen. Run it before every Linux build.
The translator itself is the family's, in Kit/wpf2ava.py; this file holds only what is KillerBench's."""
import os, re, sys
sys.dont_write_bytecode=True
sys.path.insert(0,os.path.join(os.path.dirname(os.path.abspath(__file__)),'Kit'))
import wpf2ava as w
w.configure(namespaces='xmlns:bench="using:KillerBench.Shell" xmlns:list="using:KillerBench.Engine.Core.Checks"',own_hints={'TitleSearchHint'},
 rows={'CategoryList':'bench:ToolCategory','SystemAreas':'bench:ToolCategory','CheckTabs':'bench:CheckTab','TitleSearchResults':'bench:SearchDestination',
  'SessionHistory':'bench:SessionReport','{Binding Checks}':'bench:SessionCheck'})
CONTROLS={'WordmarkFont','WordmarkAccentFont','BrandSansFont','PrimaryButton','OutlineButton','BareButton','DarkTextBox','TextBox','DialogPickerTextBox','ComboBox','ComboBoxItem','DarkComboItem','DarkComboBox','Button',
 'PickerPlaceRow','PickerRow','PickerName','PickerMeta','PickerViewBtn','PickerColBtn','RowTemplate','IconTemplate','DetailsTemplate','PanelStack','PanelListCols','PanelIconGrid',
 'RailButton','SmallGlyphButton','ChromeButton','ChromeCloseButton','SurfaceButton','MenuGlyph','MenuIcon','CardMenu','CardSlot','CardLabel','CardCaptionWidth','CardQuickButton','CardSwatch','CardSegment','CardToggle','OverlayCloseButton',
 'FlyoutCard','FlyoutGrain','KsToggle','ToolbarButton','CheckBox','RadioButton','ThemeRadio','ThemeCheck','AccentDot','PanelMenuItem','DialogCard','Card','DangerRed','WarningAmber','InfoBlue','Expander','ListBoxItem','ProgressBar',
 'ScrollCueBase','ScrollTopCue','ScrollBottomCueBrush','ScrollBottomCue','ScrollLeftCueBrush','ScrollLeftCue','ScrollRightCue'}
# The page shows its text, its area's checks and its report. Every option below belongs to a Windows tool, and so do the old findings list,
# the repair list beside it, and the captures and saved workflows. They aren't on Linux at all, instead of being there and hidden.
WINDOWS_ONLY=('DetailsPanel','MainAutoRepair','NativeCapabilityStatus','RecipeSelectionPanel','AdvancedTools','KnowledgeTools','ComponentCleanupSettings','CheckAbout','CheckFixes','ToolMore',
 'MainWorkflow','CategoryWorkflow','SymptomChips','OverviewOpenCaptureButton','OpenSavedWorkflowButton','SessionSourcesExpander')
def named(e,name):
    return next((x for x in e.getElementsByTagName('*') if x.getAttribute('x:Name')==name),None)
def drop(e):
    e.parentNode.removeChild(e); w.hand['only on Windows']+=1
TAB_STATES={'{Binding IsArea}':'Area','{Binding IsRunning}':'Running'}
def own_template(e):
    """A style with a template of its own drops the one it is based on, and in WPF the triggers go with it. Here they would stay and
    color the row anyway. So such a style takes over the plain setters and isn't based on anything."""
    bases={s.getAttribute('x:Key'):s for s in w.load('Themes/Instrument.xaml').getElementsByTagName('Style')}
    for s in e.getElementsByTagName('Style'):
        base=bases.get(s.getAttribute('BasedOn').removeprefix('{StaticResource ').rstrip('}') or None)
        own={x.getAttribute('Property') for x in w.kids(s) if x.tagName=='Setter'}
        if base is None or 'Template' not in own: continue
        s.removeAttribute('BasedOn'); w.hand['style with a template of its own']+=1
        for x in w.kids(base):
            if x.tagName=='Setter' and x.getAttribute('Property') not in own: s.insertBefore(s.ownerDocument.importNode(x,True),s.firstChild)
def page(e):
    own_template(e)
    for x in w.kids(named(e,'CheckDetail')):
        if x.getAttribute('x:Name').endswith('Settings'): drop(x)
    for name in WINDOWS_ONLY:
        x=named(e,name)
        if x is not None: drop(x)
    # Windows locks the tabs with its workflow box. Here the window locks them itself.
    for a in('ItemsSource','IsEnabled'):
        if named(e,'CheckTabs').hasAttribute(a): named(e,'CheckTabs').removeAttribute(a)
    # Captures belong to Windows. Here the same button in History opens log files, and Logs.Linux.cs takes what is dropped.
    logs=named(e,'HistoryOpenCaptureButton'); text='{DynamicResource Str_Shortcuts_OpenEvidence}'
    for a,v in(('x:Name','OpenLogButton'),('Content',text),('AutomationProperties.Name',text),('Click','OnOpenLog')): logs.setAttribute(a,v)
    for a in('AllowDrop','Drop','PreviewDragOver'): e.removeAttribute(a)
    # Avalonia's lists have no groups, so the search puts its headings between the rows itself.
    drop(w.kids(named(e,'TitleSearchResults'))[0])
    for x in list(e.getElementsByTagName('*')):
        for a,v in list(x.attributes.items()):
            # A native build has to know what the selected thing is.
            if v=='{Binding SelectedItem.Title, ElementName=CheckTabs}': x.setAttribute(a,'{Binding ((bench:CheckTab)SelectedItem).Title, ElementName=CheckTabs}')
            elif v in FACE: x.setAttribute(a,FACE[v])
        # A tab can be the area's own and can be running. Both would become one class, so each gets a name that Areas.Linux.cs sets.
        if x.tagName=='DataTrigger' and x.getAttribute('Binding') in TAB_STATES: x.setAttribute('Value',TAB_STATES[x.getAttribute('Binding')])
        # Contrast shows as the Black theme here, so its own colors aren't needed.
        if x.tagName=='Trigger' and x.getAttribute('Property')=='a11y:HighContrastResources.IsActive': drop(x)
        if x.tagName in('MultiTrigger','MultiDataTrigger') and any('HighContrastResources.IsActive' in c.getAttribute('Binding')+c.getAttribute('Property') for c in x.getElementsByTagName('Condition')): drop(x)
        # The window tells the drawing which part each row is, because a style can only set a property whose type it knows.
        if x.tagName=='Setter' and x.getAttribute('Property')=='icons:MachineMapPanel.Part': drop(x)
    # The open side tab's name with the keyboard on its tab. A style here can ask for that itself (KEYED below).
    for x in list(e.getElementsByTagName('MultiDataTrigger')):
        if 'icons:SideTabFace.IsOpen' in x.toxml() and 'IsKeyboardFocusWithin' in x.toxml(): drop(x)
    # Windows can open a saved workflow in History. Here it has this session's results.
    for x in e.getElementsByTagName('TextBlock'):
        if x.getAttribute('Text')=='{DynamicResource Str_Workspace_HistoryHint}': x.setAttribute('Text','{DynamicResource Str_Workspace_SessionHint}')
    # Nobody guesses that the power supply stands for starting up, so a part of the machine says what it checks.
    for x in named(e,'SystemAreas').getElementsByTagName('Setter'):
        if x.getAttribute('Property')=='ToolTip': x.setAttribute('Value','{Binding Hint}')
    # The dots in the corner. Windows sizes the window from its edge, and here the dots do it too, so they need a name and take the pointer.
    grip=next(x for x in e.getElementsByTagName('Canvas') if x.getAttribute('Width')=='13' and x.getAttribute('VerticalAlignment')=='Bottom')
    grip.removeAttribute('IsHitTestVisible'); grip.setAttribute('x:Name','ResizeGrip'); grip.setAttribute('Background','Transparent')
    # The translator gives Consolas the interface's font. Raw output has columns, so MainWindow.Linux.cs gives these two a fixed width.
    for name in('EvidenceBox','ActivityLog'): named(e,name).removeAttribute('FontFamily')
    box=named(e,'EvidenceBox');box.setAttribute('ScrollViewer.HorizontalScrollBarVisibility',box.getAttribute('HorizontalScrollBarVisibility')); box.removeAttribute('HorizontalScrollBarVisibility')
FACE={'{TemplateBinding IsMouseOver}':'{Binding IsPointerOver, RelativeSource={RelativeSource TemplatedParent}}'}
# A style can only ask for a property whose type it knows. StateClasses.cs turns these two into classes.
CLASSES={'[icons:SideTabFace.IsOpen=True]':'.tab-open','[icons:MachineMapPanel.IsDrawn=True]':'.drawn','[icons:MachineMapPanel.IsDrawn=False]':':not(.drawn)'}
KEYED='''  <Window.Styles>
    <Style Selector="bench|SidebarTabButton:focus-within TextBlock.tab-open, ListBox#CategoryList > ListBoxItem:focus-within TextBlock#CategoryText.tab-open">
      <Setter Property="Foreground" Value="{DynamicResource SideTabFocusTextBrush}"/>
    </Style>
  </Window.Styles>
'''
WRITE=w.write
def write(p,s):
    for old,new in CLASSES.items(): s=s.replace(old,new)
    if p.replace('\\','/').endswith('Shell/MainWindow.axaml'):
        if s.count('  </Window.Resources>\n')!=1: raise SystemExit('translate: the window has no place for the style of the open side tab')
        s=s.replace('  </Window.Resources>\n','  </Window.Resources>\n'+KEYED)
    WRITE(p,s)
w.write=write
# KillerMCP drives the Windows app only, so its repair options and their heading go.
def settings(e):
    for x in list(e.getElementsByTagName('TextBlock')):
        if x.getAttribute('Text')=='{DynamicResource Str_About_KillerMcp}': drop(x)
    drop(named(e,'AgentRepairsBox'))
LOAD=w.load
def load(p):
    e=LOAD(p)
    if p=='Shell/MainWindow.xaml': page(e)
    if p=='Controls/AppSettingsDialog.xaml': settings(e)
    # Every Y="-5" lifts a wordmark. Its two fonts make a taller line here than in WPF, so it needs less lift to sit where Windows has it.
    lift='-1.1' if p.startswith('Shell/') else '-0.6'
    for t in e.getElementsByTagName('TranslateTransform'):
        if t.getAttribute('Y')=='-5': t.setAttribute('Y',lift); w.hand['wordmark lift']+=1
    return e
w.load=load
w.themes_and_languages()
w.follow_named()
w.run('Controls.xaml (used part)',lambda:w.dictionary('Controls/Controls.xaml',CONTROLS))
# App.xaml only names the files the app loads, and Program.cs loads them.
w.run('MainWindow.xaml',lambda:w.window('Shell/MainWindow'))
w.run('dialogs',lambda:[w.dialog('Controls/'+d) for d in('ConfirmDialog','AppSettingsDialog','FileDialog')])
w.report()
