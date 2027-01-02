# KillerBench Changelog

## [2.1.0] - 2027-01-02

2.1.0 has a new look, names who made a device, and adds Dutch and Thai.

### Security

- When setup for everyone replaces a copy for one account, another program can no longer redirect it into deleting files elsewhere.

### Fixed

- Repairing an installed program, removing an app and, on Linux, removing an old kernel say beforehand that they can't be undone. Resetting the proxy of Windows services shows the whole setting first.
- On Windows, a restore point, drive optimization or BitLocker request that failed or was stopped no longer blocks every later one. A computer can be renamed more than once.
- On Windows, KillerBench opens even when the graphics driver hangs as it starts.
- On Linux, the tabs and the cards at the end of a page no longer get stuck in an endless loop at certain window sizes.
- Reliability history and the check of Windows Installer's cached packages work, and the checks of service triggers and of how services start finish.
- The Windows Update history can be read in the Americas and other time zones behind UTC, and its times are right everywhere.
- The audio check works without default speakers or a default microphone, and says which one is missing.
- A Microsoft Defender scan that takes longer than 45 seconds is reported as started, and the check for waiting print jobs notices when Windows keeps them in another folder.
- Recent application errors shows the newest records on a PC that has very many, and says which older ones it left out.
- A check that needs administrator rights says so, and the one for unquoted service paths finishes without them.
- On a PC without a graphics card, the Windows installer no longer keeps the processor busy with its progress bar.
- Looking up an error code shows the answer right away, and on Windows an area gets its dot in the sidebar as soon as its check is done.
- The report on an opened log file explains its findings in your language.
- On Linux, About says when KillerBench was updated while it was open, and how to get to the new version.
- A file name typed with a dot at its end is saved with one dot instead of two.
- In a low window, the theme and language menus scroll instead of cutting off their last rows. On Windows, the toolbar and the footer are the right size in languages such as Chinese, Arabic and Hindi.
- The address bar in the file window no longer reaches into the title bar.

### Changed

- Every theme but 98SE has new icons and a new look: tabs, buttons and fields cut from paper, square corners, and highlighter strokes behind headings and the open tab. The installer matches.
- Blood, Greed and Cyanotic are one theme now, Bruised, and Malaise and Ectoplasm are colors of Delirium. If you use one of them, you keep its color. Bruised, Delirium, Sepulchre and Mourning each come in eight colors.
- JSON answers of the Windows command line are short and say what they leave out. Add `--full` to get everything.
- On Windows, a check that couldn't finish and found no problem has a yellow dot at the bottom of the window instead of a red one, and says "Nothing wrong found so far" there, in History and in saved reports.
- The buttons at the foot of the sidebar are larger. A right click on them, or Alt+Shift+Plus, Minus and 0, changes their size.
- Right-click menus grow with the app size, and a tab's tooltip shows its whole name.

### Added

- KillerBench names who made a device from lists it brings along. On Windows, type a hardware ID or a MAC address into the code box under Devices. The command line does it on Windows and Linux, for screens and boards too.
- Dutch and Thai, which makes 30 languages.
- Shortcuts that are the same in every Killer app: Ctrl+Tab, Ctrl+Shift+Tab and Ctrl+W for the tabs, Alt+Shift+K for the theme, Alt+Shift+J for the language, Shift+F12 for the release notes and Ctrl+Q to exit.
- Exposure, a theme that looks like a damaged strip of film, in eight colors.

## [2.0.0] - 2026-12-28

2.0.0 brings KillerBench to Linux, finds and repairs everyday problems from the search box, and explains its checks and repairs in plain words in every language.

### Fixed

- Start check on Declutter Windows runs its review, instead of closing KillerBench with an error. Its three power changes say what will be different and wait for your yes, and those for the timers and hibernation no longer stop with an error, here and on the command line.
- A report can be saved as a web page in the Trash Polka theme, instead of closing KillerBench.
- A check that was stopped before its end says that the rest wasn't checked, instead of that everything checked out. Home doesn't show its area as clear, and counts everything it didn't get to.
- A check that only gives information says that nothing needs fixing, without counting 0 passed checks.
- A repair that needs a restart, such as the memory test, is checked after Windows has started again, instead of asking for a restart forever. That includes repairs started with an older version.
- A repair that couldn't start because the disk was full can be started again once there is room, instead of being held back as unfinished.
- Setting a network adapter's MTU works on an adapter whose settings were never changed before, instead of failing halfway.
- A copy installed from the Microsoft Store updates on a PC without .NET. It downloaded the regular installer, which needs .NET, and now it takes the Store's, which brings its own.
- KillerBench reopens after an update on a computer that has both `HTTP_PROXY` and `http_proxy` set, instead of staying closed.
- Names with umlauts, accents or another alphabet, such as those of devices, printers and apps, are shown as Windows has them, instead of with wrong characters. A network adapter with such a name can be checked and repaired too.
- A check's tab still has its report after you click the area it belongs to, instead of going back to its start page.
- The report of a change you made no longer lists KillerBench's internal names, and a report's technical details show the time on your clock, instead of UTC without saying so.
- A screen reader speaks the messages at the bottom of the window, such as how a check ended. It also says which page is open in the sidebar, instead of calling Diagnostics selected on Home and History.
- A fast spin of the mouse wheel scrolls pages and dialogs the whole way, instead of losing turns while KillerBench is busy, and each turn moves them further.
- Pages with their own switches, such as Privacy and BitLocker, no longer say that nothing there changes your PC. They say that the check only reads and that something changes only when you choose and start it, and Privacy explains in plain words what a change touches.
- On pages that scroll, the scrollbar and the shadow for more below are at the page's edge, instead of inside it. An area's overview has its scrollbar again, and the Privacy page has one instead of two.
- Words typed in the title bar's search box stand beside its icon and are no longer cut off, and its hint can be read to the end in every language. The list of results no longer opens by itself when you change the language.
- Pictures show their thumbnails in the file dialog's icon view again, instead of a plain icon. They are sharp on scaled displays, phone photos stand upright, and a picture that is only online isn't downloaded just to show it.
- On Windows, the file dialog lists your pinned folders and drives as soon as it opens. One slow network drive kept the list empty for 8 seconds and then left most of it out.
- Closing KillerBench in the Trash Polka theme also ends the copy of it that draws the theme's pictures, instead of leaving it running without a window until it's done.
- A long name in the file dialog ends in "..." beside the last letter shown, in every language and every list, and keeps its beginning. In icon view it gets two lines.
- In right-to-left languages, the picture of the PC no longer has mirrored labels, a line too long for the top of a card starts at its beginning, and shortcuts, drive names and the author's name in About keep their brackets, colons and quotes in place.
- The theme and language menus open in the page beside the sidebar, instead of on top of it, and a second click on the button closes them, as on the file picker's sort button. A second right-click on the sidebar closes its menu too.
- Text and pictures that were hard to see are clear in every theme: selected words in text boxes, which couldn't be read at all in the 98SE theme, the heading over the Windows Update database recovery options, the selected search result's picture, the violet shortcut group, and the red of delete buttons and errors.
- The Trash Polka theme's name is translated in every language, and so are the other theme names in Hindi, Indonesian and Persian and the Home tab in Korean and Swedish.
- Chinese, Japanese and Korean characters in titles and headings match the size of the Latin letters beside them, and a key such as Ctrl+Shift+Plus stays on one line in the F1 shortcuts.
- Gray buttons such as Cancel stand out from the pane, card or window behind them, and every button changes under the mouse, in every theme. In most themes, gray buttons had the same color as the pane they were on, and some buttons hardly changed.
- Pressing a key no longer draws a frame around a whole page or list. Buttons and text boxes keep their focus ring.
- History has the clock from its tab beside its heading, instead of the picture for Diagnostics.
- The window has the raised frame of Windows 98 in the 98SE theme, as the dialogs have, instead of ending without an edge.
- The page's shadow falls on the footer, instead of stopping at its edge. In Trash Polka, the footer and the buttons keep their part of the picture when the window is resized or a page scrolls.

### Changed

- What a repair will do is said in everyday words before you confirm it, with what can go wrong, instead of in terms only a developer knows. The same goes for how it ended, what to do next, and many names: Clear the print spool is now Delete all waiting print jobs.
- Checks, repairs, Windows services, option tips and saved reports are in the language of the window, and the search finds checks and repairs by those words too. What a check finds on Windows is still written in English.
- Every page uses its whole pane, instead of leaving most of it empty. A check says what it looks at and what it can fix, an area says what each of its checks is for, and checks, problems, repairs, reports and History lead on to what fits.
- A check's name is the heading of its page, with its area under it, instead of the area's name on every page.
- Home, the areas and History are tabs down the left, and the open one runs into its page, instead of a filled button. The activity log opens beside the app buttons, under the tabs.
- The tabs of open checks moved into the title bar, which leaves more room for the page. Each has the icon of its area. A long name gets a wider tab while the title bar has room, and tabs that don't fit are in a menu.
- When many tabs need the room, the search box folds to its icon until you click it. On Linux, a right-click on the title bar can put the tabs back into a row of their own.
- The whole title bar, the footer, App Settings, questions, the file dialog and tooltips grow and shrink with the app's size, and the smallest window grows with it, as far as the screen allows. In the 98SE theme the window buttons fill the title bar.
- In the 98SE theme, tabs are raised and pages are gray like Windows 98's, with white cards and tables on them.
- The file dialog shows Killer icons for folders, drives and common file types, drawn in pixels in the 98SE theme. A switch in the theme menu brings back your system's own.
- The Session sources card has four tiles in two rows. Workflows and Repairs are gone, because all they did was close the report, and so is the pencil that rearranged the tiles.
- Right-clicking a text box opens the same kind of card as the other menus, with Undo and Redo on it.
- The ring around the control the keyboard is on is a solid line with thin black and white edges, instead of a dotted one, and a mouse click hides it. The 98SE theme keeps the dots.
- In the F1 shortcuts, Tab goes through the marked keys of the keyboard map, and a screen reader reads what each one does.
- Film Grain works in the 98SE theme too. It's on the white areas, such as cards, tables and the search box, and the gray surfaces stay clean.
- The Light theme's accent colors are highlighter inks. Buttons, switches and selected rows are filled with the ink, headings, the open tab's name and the app's name stand on a marker stroke, and links, icons and small text are dark, so every accent is easy to read. Text boxes and drop-downs are paler than the window around them.
- Uninstalling deletes KillerBench's program files, and an update deletes the copy it replaces and those that earlier updates left behind. Your reports, your settings and any files of your own in its folder stay.
- On Windows, updates check the publisher by name, as in the other Killer apps, and one that runs as administrator goes through when the certificate server can't be reached. From this version on, an installed copy starts the signed installer itself, so Windows shows its publisher when it asks for permission.
- The app icon has the same outline, blood lines and shadow as the other Killer apps' new icons. It is sharp on scaled displays, and it stands in front of the name in dialogs too.

### Added

- KillerBench for Linux, with the same window and a command line. 48 checks look at packages, services, disks, startup, the network, devices, browser extensions and signing in, 24 everyday problems can be searched for, and 25 repairs show what they will change before you confirm them.
- On Linux it comes as a .deb, an .rpm, an AppImage and a .tar.gz, for 64-bit PCs. Repairs that need an administrator ask for your password and come with the .deb and the .rpm.
- On Linux, a repair is offered on the systems it was tested on, and everywhere else KillerBench shows the command.
- On Linux, KillerBench checks for a new release as on Windows. The AppImage updates itself, taking only releases signed with the Killer Tools package key, a .deb or .rpm gives the command that updates it, and the .tar.gz opens the release page.
- On Linux, finished checks stay in History after you close KillerBench. It keeps the newest 50 on your computer, and an old one shows the day it ran and says that nothing was checked again.
- On Linux, log files can be opened from History, with Ctrl+O or by dropping them on the window: text logs, packed .gz logs and saved system logs. KillerBench points out the trouble it knows, with the line where it stands, and shows the log's own lines beside it.
- On Linux, the command line looks up who made a device by its number, as on Windows, in a data file that you bring. It takes the numbers as `lspci` and `lsusb` show them, and asks nothing over the network.
- The search in the title bar finds 82 everyday problems on Windows, such as a printer that is offline or Wi-Fi that keeps dropping. Each one opens in its own tab, checks what can cause it, and offers a repair when one fits.
- On Windows, 17 repairs that only the command line had are in the window, each in its area: emptying the whole print queue, giving a drive its letter, enabling a network adapter, leaving a stuck Safe Mode and more. Each one looks first and changes only what you confirm.
- A repair that was cut off stands at the top of History, also when it was started on the command line. You can look at it again without repairing anything, and close its record so the same repair can run again.
- On Windows, the Privacy page shows KillerBench's last change of a setting and can put the old value back, after you confirm it. If the setting was changed again since, or a policy controls it now, it says so instead. Until now only the command line could undo one.
- About says when it couldn't check for updates, such as without internet, so that it never looks up to date by mistake. When GitHub limits a busy network, KillerBench finds the newest release another way.
- KillerBench opens at the size and place it was closed at, and maximized if it was. On a Wayland desktop only the size comes back, because the desktop picks the place.
- App Settings has an Animations switch, on by default. Dialogs, tabs, the activity log, the window and a change of theme now fade or slide smoothly, whatever your system's own animation setting is.

## [1.2.1] - 2026-12-19

1.2.1 replaces the result cards with a table.

### Fixed

- In Arabic, Hebrew, Hindi, Indonesian, Persian and Urdu, a check that passed says so, instead of using the word for erase or clean.
- The status words in a report are easy to read in every theme.

### Changed

- Results open as a table with one row for every check: its status, what it found, and the repair when there is one. Checks that passed are listed too.
- A report is titled with the check it ran instead of a workflow number.

## [1.2.0] - 2026-12-19

1.2.0 adds Swedish, Korean, Arabic, Hebrew, Persian, Urdu, Hindi and Indonesian and makes the Trash Polka Yellow accent a real yellow.

### Security

- A Local System scheduled task refuses a program, working folder, or existing file or folder named by its full path in the arguments, when a non-administrator can change it, including a program in a folder where other files can be added beside it.
- Third-party update checks load Microsoft.WinGet.Client only from the all-users PowerShell 7 module folder, only when Microsoft signed it, and by its full path. A copy installed only for the current user is no longer used.
- The shared repair journal holds its folder open while it is written, and it and the shared repair lock refuse a folder that redirects elsewhere.
- PowerShell started by an elevated KillerBench runs from System32 with Windows' own environment and PowerShell's own modules, so nothing in the user's module folders or variables runs as administrator.
- Updates that need administrator rights are refused when the environment sets a variable that loads code into a process, such as DOTNET_STARTUP_HOOKS, and the app ignores startup hooks entirely.
- Updates require the release signing key, not only the publisher name. An update applied as administrator also refuses a signature whose revocation cannot be checked online.
- The portable app run as administrator unpacks into a ProgramData folder only administrators can change, instead of the user's profile, and every portable run keeps its files locked against changes until the app exits.

### Fixed

- Setup updates a copy installed from the Store package, with either the Store package or the regular installer, instead of stopping at "The existing inventory claims an unknown or duplicate payload path."
- Changing the language while a Tools area is open now retitles its checks and tabs too, instead of leaving them in the previous language.
- A window snapped to half or a quarter of the screen has square corners and keeps its 1px edge, and one snapped to the whole screen drops it like a maximized one.
- In Light, text fields have a darker edge, so they stand out from the window.
- The keyboard shortcuts card fits its list and keyboard map, instead of stretching to its widest size and leaving them in empty space.
- Enter in the file dialog's list opens a highlighted folder, or accepts the highlighted files like the Open button.
- One mouse wheel notch scrolls 120 pixels at the Windows default in the file dialog's folder tree and the card customize drawer, up from 60 and 40 pixels.
- A tab joins its page without a seam line at app sizes other than 100%.
- A Trash Polka tab keeps its ink after it moves, instead of turning gray.
- The arrow on a card tile is as bright as its label.
- Under the 98SE Yellow accent, a turned-on card tile shows dark text.
- The installer's error box keeps 8px around its message and OK button, instead of up to 22px.
- A blocked portable folder shows its error in your language, instead of always in English.
- The file dialog's Open and Up buttons work as soon as the folder is read, instead of waiting for every row to be drawn.
- The file dialog resizes from the edge you can see, not only from the shadow around it, and in a right-to-left language it resizes the side under the pointer.
- The file dialog's recent locations open with F4 or Alt+Down, and the arrow keys walk them. Screen readers now name its location box, sort button and file list.
- In 98SE the file dialog's location row sits under the caption band instead of climbing into it.
- In a right-to-left language the file dialog's location box still reads left to right.
- The file dialog lists OneDrive below Pictures with Explorer's icon, only while Explorer shows the account.
- The file dialog names Music, Videos and hard drives without a label in your language, no longer cuts off the bottoms of letters in its list, and keeps sizes and dates in order in right-to-left languages.
- The shadow at a scrolling edge is lighter in the Light theme.
- New folder opens a folder that a slow share makes after the timeout, instead of reporting only the timeout, and a folder listing that finishes in time is never reported as timed out.
- A dialog title's shadow covers the wordmark only, never the words after it, and on Light it is faint instead of a gray smudge.
- A confirmation heading that names a file, or holds letters the heading font can't draw, uses the interface font at 14px instead of mixing two faces.
- A card or menu opened from a sidebar at the top or bottom of the window sits at the pane's right corner, under the buttons that open it.
- Under 98SE, the theme menu's names sit level with their rings.
- The footer bar fills as a full system scan, its repair checks or a servicing monitor work through their steps, instead of sliding back and forth, or standing still with Windows animations off.
- A full system scan's report no longer offers Review maintenance options, which opened Cleanup whatever the scan had found.
- A check with no repair hides the Auto-repair box instead of showing it grayed out.
- In App Settings, the heading sits 8px under the title bar, like the body's sides.
- Ctrl+Shift+0 puts the app back to 100% size. Windows kept the key for switching keyboard languages, so it did nothing.

### Changed

- The main button reads Start check instead of Run diagnosis, everywhere it is named.
- Cleanup's targets sit in a three-column table, so every box lines up with the one above it.
- Each check opens in its own tab, with its options and its latest report, instead of a stack of folding boxes. The first tab lists the area's checks, and open tabs stay put when you move to another area.

- The Trash Polka Yellow accent is a bright yellow with dark text on selected rows and turned-on tiles, instead of a brownish gold.
- The language menu stays open after you pick a language, and a pick that changes the reading direction turns the menu and moves it beside the rail.
- Dialog buttons, card toggles and segment buttons carry less padding at their sides.
- The title bar is 29px, as in KillerPDF, with the wordmark in KillerPDF's place. The About card and the What's new notes sit 4px in from the edge instead of 8.
- Confirm dialogs have 16px around their text and buttons instead of 24.
- In Blood, Greed and Cyanotic, panes are a shade lighter and their borders brighter, so they stand out from the window background. Exported reports use the same colors.
- In the Black theme, panes are lighter than the window behind them and menus are lighter than the panes, so each one stands out.
- The footer's version, PORTABLE and copyright links brighten to the theme's text color under the pointer, without an underline, and turn red while clicked. Enter and Space open them, and screen readers announce them as links. The copyright opens thekiller.net.
- The file dialog carries the wordmark and app icon in its title bar, keeps 16px at its sides with its panes 8px apart, and puts File type on the File name row. Its recent locations list drops straight from the path box like a dropdown, and the arrow turns red under the pointer.
- Dropdown lists come straight off their box with square corners where they meet, keep their full shadow and carry the film grain, and a dropdown near the window's foot opens upward.
- A confirmation that defaults to Cancel shows its action button in red, so the risky choice stands out.
- A divider separates every card's header from its tiles, and card dividers and menu separators fade out toward their ends.
- A card header line too long to fit fades out at its end instead of ending in an ellipsis. It scrolls to show the rest once after the card opens, unless Windows animation effects are off, and again when you point at it, as tab titles do.
- A card tile's caption wraps in full instead of stopping after two lines, and a card widens its tiles when one word, such as a long Russian or German one, is wider than a tile.
- A card tile can open a grid of further tiles beside the card. A grid of one or two tiles is only as wide as its tiles, and four tiles sit two by two. On a card with five tiles, the last two spread across it instead of leaving a blank spot.
- Every button fills with the selection color while pressed, including card segments and toggles, check rows, column headings and the window's caption buttons.
- The horizontal scrollbar floats over scrolling views, as the vertical one does, instead of taking its own strip along the bottom. 98SE keeps its Windows 98 bar row.
- Checkbox and radio wells are dark on every theme, without grain under the pointer.
- Under 98SE, secondary buttons such as Cancel stand raised like the main button beside them. The main button is Windows 98 gray with black text instead of the accent color, and every button sinks when pressed.
- Under 98SE, the button Enter presses has Windows 98's black frame, and button bevels meet at their inner corners as Windows 98 draws them.
- Under 98SE, the app icon in a dialog's title bar is 19px instead of 16, so it fills the bar.
- Under 98SE, the theme menu's rows have 4px of padding with a 4px gap between them.

### Added

- Swedish and Korean interface languages. Both start as machine translations for native speakers to refine.
- Arabic, Hebrew, Persian and Urdu interface languages, with the whole window, its menus and tooltips turned right to left. Paths, commands, host names, codes, logs and the version stay left to right. All four start as machine translations for native speakers to refine.
- Hindi and Indonesian interface languages, in setup too. Both start as machine translations for native speakers to refine.
- After an update, a What's new card shows that version's changelog once. Its box, also in App Settings, turns it off.
- App Settings opens with Ctrl+, or the new gear at the bottom of the sidebar rail, after Theme. It holds the startup update check, What's new, shortcuts in menus and the KillerMCP repair options, and About now shows only the version and signature. The sidebar is 10px wider to fit the gear. Its options sit in one narrow column, Behavior first, and each lights up under the pointer.
- Alt+right-drag anywhere in a window resizes it from the nearest edge or corner, as on Linux, and the edge stays on the pointer across monitors with different scaling. Alt+left-drag still moves it.
- The keyboard shortcuts card and the website list Alt+drag and Alt+right-drag.
- The portable app shows a PORTABLE link in the footer, between the version and the copyright. It downloads the signed setup for the same version, checks it and opens it, then the portable copy closes.

## [1.1.0] - 2026-11-22

1.1.0 introduces a graphical diagnostic workspace alongside improvements to captures, report exports, keyboard access, translations and update recovery.

### Security

- Update signer details now come from the signature verification itself, and the install lock has explicit access permissions.
- An all-users install can apply later updates. The elevated update compared the certificate's full name against part of it and refused every release. Update signatures must now carry the exact publisher name and pass a revocation check, falling back to an offline check only when the revocation server cannot be reached. Update metadata downloads are capped at 1 MB, and an install and an update of one folder lock each other out.

### Fixed

- Theme and language menu labels line up with their radio buttons and check boxes again, instead of sitting a pixel high.
- The theme and language menus keep 8px between their rows and the card edge on every side, and the language menu's divider has the same gap on each side.
- Confirm dialogs size to what they say, so a short prompt is narrower. The heading sits a few pixels higher, with more room above the checkboxes, and on 98SE the dialog is spaced like a Win98 message box.
- On 98SE the theme and language menus pack their rows like Win98 menus, tab titles sit centered, and the window frame is the 4px Win98 sizing frame.
- The Mourning theme highlights selections in its original peach with dark text again, instead of pink.
- Invalid captures show a controlled error, and report exports preserve open evidence and existing files when saving fails or the destination changes.
- Storage reviews refuse redirected roots and retain their directory boundary. Browser extension reviews disclose which account they cover.
- Saved workflow exports retain detailed checks and repairs with historical labels, and HTML reports support every current accent.
- Update failures explain verification rejection, denied launch and canceled elevation while keeping retry available.
- Package reviews, license links and distribution requirements now match the app across all supported languages. The footer retains the running version after theme changes.
- Overview, Investigate and History use the same themed film grain as the evidence pane and follow its on/off switch. Picked up current KillerUI file-picker, menu-card, update recovery and 98SE caption fixes.
- Scroll shadows reach the workspace pane edges, and the obsolete chevron is gone while the far-left utility rail remains.
- The file picker loads icons and picture previews in the background, refreshes overwritten previews, and restores its position on any monitor. Scrollbar buttons have localized screen-reader names.
- Saved workflow and validation reports write their timestamps the same way on every Windows region, so Thai and Finnish settings no longer give years like 2569 or times like 14.30.
- The disk-busy and shadow-storage checks read the decimal comma that Windows tools print on German, Finnish and other regions, instead of reporting no samples or unrecognized sizes.
- A per-user update reopens KillerBench even when antivirus or a locked-down PowerShell stops the update helper from loading.
- An update started from an administrator's copy reopens KillerBench at normal rights. An update that is applied but cannot record its version in the registry now finishes and reopens instead of reporting failure.
- Update downloads stream to disk with a size cap and an overall deadline, and the update check reads only the release's own fields, so release notes that quote them cannot confuse it.
- Updating KillerBench no longer removes a relaunch another Killer app scheduled for its own update.
- No repair can start once an update is handing off, so closing for the update never cuts a repair short.
- A failed update says when another installation is running, the disk is full or Windows policy blocked it, instead of one generic message.
- The file picker no longer stalls on a disconnected network folder when it opens, a relative or malformed path typed in the path box is refused instead of being looked up against the wrong folder, a pattern such as *.log typed in the name box filters the list, and a full path typed in the name box can be accepted even when the shown folder failed to list.
- Changing the file type in the save picker while the name box holds characters no file name can carry keeps the name as typed and shows the invalid-path message.
- About opens at once instead of waiting on the signature check, which can stall for many seconds on a network that drops revocation traffic; the publisher and thumbprint fill in when it finishes.
- A folder typed into the file picker that cannot be opened keeps its reason on the status line after the picker goes back to the last folder that listed.

### Changed

- The Session sources, Knowledge pack and sidebar appearance menus are KillerUI tile cards: icon tiles three across, related actions on their own row, and each tile shows its keyboard shortcut under its name. Large icons and Text under icons stay dimmed on the appearance card.
- Synced the shared controls and themes with current KillerUI: menus and cards keep an even 8px edge, labels sit centered on their check and radio marks, the Dark, Black, Light and Trash Polka menus and text are brighter for contrast, Trash Polka text fields are black, file names in the title bar use the language's own fallback fonts, and the Trash Polka art is cached on disk so it paints faster.
- Reorganized the workbench around an illustrated system map, six symptom entry points and resizable evidence with coverage charts and finding cards. One sidebar on the left lists Home, every area and History, with the console, help, language and theme buttons pinned at its foot, and it drops to icons only below 900 effective pixels or when "No text" is chosen from its right-click menu. Search stays in the title bar, and the map fills the taller default window when screen space permits. Home carries six symptom buttons above the monitor, and each one opens its area and runs the matching check. Each area page lists its checks as rows under a header that holds the area name and the Run and Stop buttons, and the selected row opens in place with that check's options and repair consent. History uses the same header and row style, with the open-workflow and open-capture buttons in its header. Selecting a History row opens it in place with the outcome and each check's state, and its Full report and Raw output buttons swap in the complete views. The separate Investigate page is gone, since the Home symptom chips do the same job in one step, so Ctrl+1, Ctrl+2 and Ctrl+3 now open Home, the current area and History. Reports open under a single header row that holds Back, the title, the Readable report and Raw output toggle and Export, and the toggle moves under the title only when the pane is narrow. An area summary uses the same page header as the area page, lists its checks as slim rows, and marks its area in the sidebar.
- The Overview opens on a coverage gauge that shows how much of the machine was actually checked, with the worst finding's color on its inner ring and counts for fixable, to-review, unknown and fine checks. The areas are drawn as a monitor and an open tower, where each area is the real part it covers: Storage is the drives, Network the Ethernet port and Wi-Fi card, BitLocker the TPM chip, Repair the power supply, and the software areas are windows and icons on the screen. Each part glows in its finding's color with a matching badge, demo results stay labeled on the part, and narrow windows fall back to a plain list. Checks that could not run lower the coverage and are never counted as healthy, and the area summary now uses the same numbers instead of counting an unknown check as a review item too. The area summary also draws those numbers as one colored bar split into fixable, to-review, unknown and fine checks, with a legend. Volumes whose capacity was measured get a used-space bar per drive, colored by that check's finding. Checks now record measured values as typed metrics in the result and its journal, so charts never read numbers back out of report text. The window opens at the height the Overview needs instead of a fixed 780 pixels, so no blank band sits under the map. The readable report opens with the same state bar and drive bars as the Overview instead of four count boxes, each finding card carries its state as a colored stripe, and cards show a next line only when it says something specific to that finding. Investigate shows its three steps as markers in the header and draws each symptom with its area's art, and Tools heads each category with its area's art. The workspace is now one pane: Home stands the system map on the pane's floor with the monitor level with the tower, and the space above the monitor carries the coverage gauge, the map's instruction until the first check, the symptom buttons and the run and capture actions, and choosing an area, a symptom or a History result, or running a tool, swaps its details in over the page, with a Back button that swaps the page back. The session activity strip spans the whole pane, and a language change keeps the open area's details in place. History gets the same illustrated header and lists the session's results on a timeline. Search results show their area's art beside each title.
- Added grouped tool and evidence search plus workspace, capture and export shortcuts, with matching tooltips, menus, keyboard maps and translated Help tables. Text fields and dialogs use the family context menu with mouse and keyboard access.
- Updated the WinGet submission tool to Komac 2.17.2.
- Demo runs and screenshots use realistic workstation findings and normal report labels.
- Single-line text fields are as tall as the dropdowns beside them, so form rows line up instead of the text boxes standing oversized.
- The copyright at the right end of the footer ends 8 px before the corner grip, the same gap in every Killer app, and the grip's dots line up with the other apps' grips.
- Every context menu and flyout is a family card with an icon on each row: the text box menu, the knowledge pack and sources menus, and the file picker's sort and pin menus. The rail menus open from the corner of the content pane, and the knowledge pack menu drops its two lookup rows that repeated the Run button.
- A translation file that fails to load reports through the family dialog instead of a plain Windows message box.
- Toolbar buttons, sidebar rows and list rows draw the film grain over their hover fill, the way menu rows and card tiles do. Trash Polka check boxes and radio wells are solid black.
- A running scan shows as a progress bar in the footer on every page, and the part being scanned pulses on the system map.
- Reports open with a plain verdict, the problems found and one Fix button that confirms before repairing. The full technical report sits behind a toggle.
- Clicking a part that was already scanned opens its report instead of scanning again.

### Added

- Trash Polka, a new theme under 98SE: black with a tattoo-style ink background in your accent color, from eight accents with Blood red as the default. Under a Windows high contrast theme the ink steps aside for the system colors.
- Added the app icon to the Chocolatey package listing.
- The Session sources card is customizable: the pencil moves tiles between the card and its Hidden drawer, and Alt+arrow keys move a tile while editing. Open capture and Save capture always show.

## [1.0.0] - 2026-11-02

KillerBench is an all-in-one Windows diagnosis, repair and maintenance toolbox. Its first release combines a read-only Full system scan, focused repair tools, readable reports and an Engine and CLI for scripting and integration. It is free and you use it at your own risk.

### Data protection and repair safeguards

- Diagnosis stays read-only. Full system scan, saved reports and historical events cannot authorize repairs. Standard-user diagnostics run without an elevation prompt.
- Report and recipe exports preserve competing files created during export. Reports replace existing files only with explicit overwrite permission.
- Repairs require individual selection, explicit consent, fresh prerequisites and exact target checks. Durable journals track pending work, verify results and reconcile interrupted requests without repeating them. Malformed privacy and profile-removal recovery records stay unresolved without calling repair providers; privacy undo also requires recorded machine identity.
- File retention checks directory identity and refuses redirected children or cross-volume moves. Profile backups preserve ordinary WindowsApps files, record supported link omissions and verify copied files. EFS-encrypted sources are refused before copying; interrupted cleanup preserves partial results and reports recovery failures.
- Task registration rejects added triggers, actions and nondefault settings during verification. Malformed dates leave pending recovery unresolved.
- BitLocker recovery-file inspection accepts protected SYSTEM-created backups and rejects unexpected, inherited or insufficient access.
- Missing, failed, timed-out, contradictory or incomplete evidence stays unknown and blocks dependent repairs. Independent checks can continue when one provider fails.
- Operations have deadlines and Stop support. Cleanup rechecks cancellation before removal, late results cannot count as success, and uncertain outcomes block further repairs until reviewed.
- Installed copies use a verified installer; portable copies update their launcher. Updates verify image and publisher through staging, publication and relaunch, including queued launches. Failed updates preserve verified recovery images and instructions. Install, update and uninstall preserve preferences.
- Per-user cleanups (temporary files, shader, browser and Office caches, error reports, crash dumps, thumbnail and icon caches) clean the account signed in to Windows even when KillerBench was elevated with another administrator's credentials. The Outlook cache reset declines in that case, since Outlook's settings and credentials belong to the account KillerBench runs as.
- A repair whose tool never started (missing, refused, or out of time before launch) is reported as a failure with nothing changed, so it does not hold up later repairs.
- Registry DWORD repairs leave an existing value of another type unchanged instead of converting it.
- Restore-point descriptions, printer queue names and package identities reach elevated PowerShell as encoded data, so no character in them can end a quoted value and run as script.
- Profile copies and task registration defer app updates and closing until the active operation stops. Failed portable updates preserve executable copies and recovery instructions.
- Windows and app updates recheck the exact package and version before installation. Feature upgrades and restarts require separate consent; onboarding installers require a valid signature from the confirmed vendor.
- Service recovery checks configuration, executable files and dependencies, preserves startup settings, and requires stable Running observations before reporting success. The Windows Update data-store reset restarts every service it asked to stop, even when the stop fails partway. Network and printer repairs bind to the selected adapter or queue; interrupted MTU writes remain uncertain.
- Diagnostic reports preserve failed proxy reads and invalid Group Policy timestamps as unknown. Entra reports and journals include join and token flags without account or device identities.
- Setup checks destination ownership and elevated access, recognizes registered custom installations, and preserves recovery folders. Uninstall removes matching registration, shortcuts, the PATH entry and start-with-Windows, waits for every running copy including an elevated one, retains files and shows their location.

### Diagnosis and workflows

- Full system scan covers 49 diagnostic areas with selectable checks, numbered progress, readiness verdicts and a saved local journal. Focused diagnostics group results into 11 outcomes, with detailed evidence available through expert options.
- Tools are organized into Diagnostics, Repair, Updates, Devices, Network, Apps, Maintenance, Onboarding, Security, BitLocker, Privacy and Storage. Navigation and utility icons stay together on the left; output opens when needed with an 8-pixel resizable divider, wrapping content and a corner export icon. Rail flyouts open right. Each section has its own tools, spaced checklists and labeled error-code lookup. The app opens on Diagnostics.
- Refreshed demo screenshots, translated interface labels and report guidance, and updated help and technical pages in all 20 languages, including the full CLI reference. Original technical definitions and captured evidence retain their source language.
- Common problems evaluates installed recipes in one session, expands prerequisites and limits collection time for each area.
- Symptom triage connects Windows symptoms to targeted checks and reports what was repaired, ruled out or left unresolved. Versioned recipes describe effects, preservation limits, dependencies and restart requirements.
- Workflows are available through the desktop app, Engine and CLI and operate on the local computer.

### Targeted repairs and maintenance

- BitLocker tools cover system and data-volume encryption, auto-unlock, TPM and recovery-password protectors, protection resume, recovery-file backup and recovery-password backup to Active Directory or Microsoft Entra ID. Decryption requires a second confirmation; TPM preparation never clears the TPM.
- DISM and SFC repair, component-store analysis and cleanup, and managed repair-source diagnosis include later-boot reconciliation without repeating servicing.
- Windows Update tools support data-store reset, exact-version Windows and third-party updates, BITS job retry and Defender signature refresh.
- Service recovery covers Windows Update and servicing, networking, printing, backup, security, search, audio, devices and core Windows services, with dependency ordering and preserved configuration.
- Storage tools include NTFS repair with dismount consent or restart scheduling, selected-volume optimization, retrim and hard-disk defragmentation. Duplicate review bounds actual bytes read and reports changed or replaced files as incomplete.
- Profile review includes age controls, saved plans and verified backups. Native profile deletion is excluded. Cleanup offers previews, age limits and per-file checks for temporary files, caches, error reports, crash dumps and the Recycle Bin.
- Network recovery includes DHCP renewal, DNS cache flushing, WinHTTP proxy reset, Wired AutoConfig and WLAN services. Printing recovery covers paused or offline queues, stuck jobs, the default printer and spool files.
- Windows Installer tools support product and registration repair. Recovery tools cover Windows Recovery Environment, restore points and removal of a previous Windows installation through supported rollback servicing.
- Security tools coordinate Defender quick and full scans, enable selected firewall profiles and diagnostic event channels, and register disabled signed Local System tasks. BitLocker PIN compliance has an explicit FIPS algorithm policy switch.
- Privacy and declutter tools review app permissions, camera, microphone, typing, search, Recall and AI, telemetry, suggestions, consumer content, Edge and OEM software. Supported changes have exact-value undo that respects policy.
- Additional maintenance includes Windows Search index rebuild, Windows Time source configuration, power plans and timers, hibernation, and standalone or workgroup computer renaming.
- Microsoft 365 removal and Outlook reset reviews expose supported actions only when exact prerequisites pass. Eligible current-account Microsoft 365 package removal requires a separate confirmation; ordinary Store/MSIX removal remains blocked.
- Onboarding provides application and setup selections. Targeted recipes take an exact adapter, device, volume, printer or package.

### Diagnostic coverage

- Windows Update and servicing checks cover scan and update history, component health, policy, deadlines, feature targeting, Delivery Optimization, BITS, reserved storage and restart state. Offline CBS, DISM, Windows Setup and compressed CBS logs include error guidance; a read-only activity monitor follows live servicing progress.
- Vitals brings together Windows and hardware details, memory, battery, disk health, reliability, hardware errors, crash reports, minidump analysis, memory diagnostics and unexpected shutdown history.
- Security checks cover TPM, Secure Boot, VBS, memory integrity, Credential Guard, Defender, Security Center, UAC, AppLocker, certificates and activation without collecting Defender exclusions or policy values.
- Storage checks cover disks, partitions, volumes, capacity, reliability, Storage Spaces, shadow storage, quotas, Storage Sense, page files and event history. Large-file, duplicate-file and application-folder reviews stay read-only and identify incomplete coverage.
- Browser extension review preserves valid results from other profiles when Firefox data is malformed and bounds directory enumeration before sorting.
- Network checks cover IP configuration, routes, gateways, DNS, Hosts, proxies, DHCP, Winsock, TCP, adapter settings and counters, firewall rules, SMB and selected-target reachability.
- Services and scheduled-task checks cover configuration, dependencies, executable presence, recovery settings, failure history and missed runs. Ordinary disabled or demand-start services are not treated as failures.
- Printing checks cover queues, jobs, ports, drivers and signatures, Point and Print policy and PrintService history. Device checks cover Device Manager problem codes, hardware classes, driver references and SetupAPI history.
- Apps and Windows Installer checks cover installed applications, packages, startup registrations, browser extensions, application errors, installer policy, sources, cache, logs and failure history matched to later success.
- Backup and recovery checks cover File History, System Restore, Windows Recovery Environment, WinRM, Remote Desktop, Remote Access, Event Collector, Event Log and WMI.

### Engine, CLI and reports

- The shared Engine separates platform-neutral primitives and declarative recipes from Windows providers, with a journaled runner and matching option defaults, limits and help across the app and CLI.
- Commands run through `killerbench` or `killerbench-cli`, with JSON output, live progress, distinct exit codes, capability discovery and recovery commands, including explicit power-setting reconciliation. The help landing page includes the full command guide. Installed copies add their folder to PATH; portable copies register nothing, and command runs leave desktop preferences alone.
- Readable reports prioritize findings and next steps beside raw output, with elevation guidance, original-line evidence, bounded previews and themed HTML or text export.
- Saved workflow journals, Windows Update captures, EVTX files and imported logs open in the report view. Historical reports retain their scope notice, incomplete imports retain coverage warnings, and empty imports show an explicit no-match result.
- Report findings link to the matching repair or Maintenance option without approving it. KillerMCP can use the installed CLI for Windows and Device Manager error-code lookups.

### Knowledge and reference tools

- Signed knowledge databases support HTTPS retrieval, activation and recovery of retained versions.
- Offline references cover Windows errors, HRESULTs, NTSTATUS, bug checks, Device Manager codes, PCI and USB IDs, MAC and UEFI vendors, and Bluetooth company identifiers.
- Driver references filter by exact hardware ID and declared OS support. Knowledge packs support schema validation, revision comparison and contextual search in the app, Engine and CLI.

### Desktop, accessibility and localization

- KillerMCP repair access is off by default and controlled from About. Disruptive agent repairs require a separate setting and desktop approval; uncertain results retain a review lock.
- The three-pane workbench combines a resizable section sidebar and icon rail, tool options, readable reports, raw output and an activity log.
- Screen readers receive names for controls and file-picker rows. Keyboard users get visible focus, arrow-key navigation within option groups, and focus that enters and returns from the About and shortcuts cards.
- Interface zoom scales reports and controls inside scrollable panes. Windows fit the starting monitor's work area, Close stays reachable in short windows, and icons remain sharp at fractional display scales. Alt+drag moves any window.
- Family file and folder pickers include title-bar Close, a sort menu, a unified fade, sunken 98SE wells and a plain arrow while dragging pinned places. Folder pickers list folders only, and Select accepts the highlighted folder. Confirmation popups use the family frame and KillerBench wordmark.
- The file picker's Accept button stays off while a folder is loading or an accept is already running, so it cannot fire twice, and a mistyped folder path returns to the last folder that worked.
- Keyboard focus cues respect the theme, Windows contrast refreshes are coalesced and restore frame colors, and picker selections keep text and icons shadow-free. Recent locations and places lists are named for screen readers.
- Twenty languages, including Slovenian, cover the app, installer, tool descriptions, options, reports, themes and action labels. Dates and numbers keep the Windows region format whatever the interface language. Saved themes, accents and languages carry across starts, and language changes preserve the app's styles.
- Thirteen family themes include accent choices, Windows contrast-theme support and readable text. Dark with the yellow accent is the default; Film Grain can be toggled from the theme menu or with Alt+Shift+G.
- Shared family themes, controls, fonts, dialogs, menus, footers and About cards keep colors, grain, geometry and spacing consistent. Outline buttons have accent borders, filled hover and deeper pressed states; caption buttons use accent hover with gray Close at rest. Light fields use family grays, 98SE uses thin bevels and compact captions, and the maximize button supports Windows 11 snap layouts. File pickers use theme content colors for files and bookmarks.
- Wordmarks and headings have a subtle bevel in their own color, and wordmarks retain their drop shadow. Dark's red accent uses the brand red.
- Hovered menu and list items use readable accent text. Theme-menu hover rows have matching left and right insets.
- List and Keyboard shortcut views share one binding table and link to the online guide. F12 opens About.
- About groups settings in two columns and can hide shortcut hints in menus and tooltips without disabling keyboard shortcuts. Hover tooltips clear large pointers while preserving custom placement.
- The tray icon's menu opens from the pointer upward, out of the notification area, the same way as in every Killer app.
- In 98SE, long file-dialog paths stay clear of the recent-locations arrow, and menu hover fill follows the selected accent.
- Light is shades of gray with nothing white: the background, sidebar and footer are the darkest gray (#cccccc), menus and bars a step lighter, then panes, then fields.
- Black table headers match the content surface, softer grain keeps dark surfaces from looking gray, and the About card fades in and out like the rest of the Killer Tools family.

### Documentation, packaging and validation

- Installer, portable and Microsoft Store packages include the GPLv3 license. The installer checks for the .NET 10 Desktop Runtime, including x64 on Arm64 Windows; portable and Store packages carry their own runtime.
- Setup creates Start menu, desktop and Installed Apps entries. Unelevated silent installs use the current account, and concurrent installs or a running app return specific error codes for deployment tools.
- Startup and manual update checks offer newer releases with checksum and signature verification. Automatic checks can be controlled from About. Family update panels wait for active repairs, and an installer-start failure opens the release page.
- The killerbench.net website includes a searchable user guide, section walkthroughs, command reference, glossary, Engine developer guide and KillerMCP setup, with documentation in 20 languages.
- The website includes captioned screenshots, keyboard references and links to other Killer Tools apps, with responsive navigation, localized accessible labels and theme-aware text contrast. Its theme menu can turn Film Grain off (Alt+Shift+G).
- Validation resources include disposable-VM plans, guarded fault injection, symptom coverage checks, isolated UI tests and synthetic demonstrations. Release checks use dedicated scratch folders and can run once for reuse by dry run and release when source and test binaries match. Release preflight checks packaged executable versions, signatures and checksums.
