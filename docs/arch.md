# Project Architecture

## Linux and Wayland

Wayland does not let applications read the global cursor position, and XWayland knows it only while the cursor is over an X11 window, that is, over the cat. So on Wayland Catomania asks the compositor:

- **KDE Plasma**: a small KWin script is loaded over D-Bus when the cat starts and unloaded when it quits. Nothing has to be installed.
- **GNOME**: the `catomania-cursor@catomania` GNOME Shell extension is installed into `~/.local/share/gnome-shell/extensions` and enabled on the first run. GNOME Shell on Wayland picks up new extensions only on login, so **log out and back in once** after the first run. If the cat still follows the cursor only nearby, check that the extension is enabled in the Extensions application. To remove it, run `gnome-extensions uninstall catomania-cursor@catomania`.

The extension and the script share only the cursor position. On other Wayland compositors the cat sees the cursor only when it is close by.

## Configuration

Settings are stored as JSON in the user configuration directory:

| OS | Path |
| --- | --- |
| Linux | `~/.config/Catomania/settings.json` |
| Windows | `%APPDATA%\Catomania\settings.json` |
| macOS | `~/Library/Application Support/Catomania/settings.json` |

| Field | Values | Default | Description |
| --- | --- | --- | --- |
| `speed` | `Slow`, `Normal`, `Fast` | `Normal` | How fast the cat chases the cursor. |
| `colorScheme` | `Ginger`, `Gray`, `Black`, `Cream` | `Ginger` | Cat fur color. |
| `dogCoat` | `Liver`, `Black`, `Red`, `Lemon` | `Liver` | Color of the dog's patches on the white coat. |
| `snakeSkin` | `Mint`, `DarkGreen`, `Blue`, `Pink`, `Yellow` | `Mint` | Snake skin color. |
| `muchiFur` | `Orange`, `Gray`, `Black`, `Beige`, `Brown` | `Orange` | Fur color of Muchi the Cat. |
| `parrotPlumage` | `Scarlet`, `BlueAndGold`, `Green`, `Hyacinth` | `Scarlet` | Parrot plumage, a macaw species. |
| `size` | `Small`, `Medium`, `Large` | `Medium` | Cat size. |
| `alwaysOnTop` | `true`, `false` | `true` | Keep the cat above other windows. |
| `paused` | `true`, `false` | `false` | The cat stays in place and does not chase. |
| `crossScreenBorders` | `true`, `false` | `false` | The cat can cross screen borders while chasing the cursor; otherwise it stays on its current screen. |
| `christmasHat` | `true`, `false` | `true` | The animal wears a Christmas hat from December 15 to January 14. |
| `sleepAfterSeconds` | number | `30` | Cursor inactivity before the cat falls asleep. |

## Localization

The interface follows the operating system's current UI culture, detected from the environment at startup. English, Russian, Spanish, Japanese, Vietnamese, Chinese, French, Italian, and German are supported; other languages fall back to English. Translations are stored in `Resources/Strings*.resx`. Animal speech is not translated.

## How it works

- `Views/AnimalWindow` is a small borderless transparent topmost window that hosts the animal.
- `Services/AnimalChaseService` runs the simulation loop on the UI thread: it reads the cursor position, advances the simulation and moves the window. While the animal is awake the loop ticks on the animation frames of the window (`TopLevel.RequestAnimationFrame`), in step with the display refresh; on displays faster than 100 Hz every second or third frame is skipped. While the animal sleeps, the loop ticks on a timer at about 15 FPS instead, so the process wakes up rarely; the same timer ticks the awake animal if the animation frames stop coming. The window is moved only when its position in pixels changes.
- `Input/ICursorPositionProvider` reads the global cursor position: `XQueryPointer` on X11, `GetCursorPos` on Windows and `CGEventGetLocation` on macOS. When the platform API is not available, the position reported by the pointer events of the animal window itself is used.
- `Abstractions/IWindowsList` lists the windows shown on the screen with their position, size, title and owner process id (`Input/WindowsListFactory` picks the implementation): `EnumWindows` on Windows, `_NET_CLIENT_LIST` on X11, a one-shot KWin script on KDE Plasma Wayland, the `GetWindows` method of the GNOME Shell extension on GNOME Wayland and `CGWindowListCopyWindowInfo` on macOS. The compositor implementations scale the logical coordinates to screen pixels like the cursor providers do.
- `Simulation/AnimalSimulator` is the pure movement and animation state machine (idle, walk, run, sleep, dragged), it does not know anything about windows and is covered by unit tests. Each animal's `AnimalSimulatorOptions` can define multiple sleeping animation variants (Muchi has two: curled up and belly up) and its own pool of pause-mode tricks. The selected sleeping animation index and current trick are passed to the drawing code in `AnimalRenderState`. Besides the common tricks, an animal can add its own animal-specific tricks to that pool, for example `CapybaraSong`, which only the capybara has, `MuchiHunt`, where Muchi crouches low, stalks, wiggles the rear and pounces (Muchi walks and runs in the same walking pose, the crouch is only used by this trick), `CatLick`, where the cat sits down, sticks a hind leg up in the air and bends down to lick the groin, and `CatHunt`, where the cat crouches low with the pupils wide and the tail tip twitching, wiggles the rear, pounces and lands pinning the prey with the front paws, pleased. Their durations come from `AnimalSimulatorOptions.TrickDurations`, and the window shows the text from `Animal.GetTrickSpeech` in the speech bubble, so the capybara sings a long "Ca-pi-baa-ra..." and four short "capibara", swinging its booty once per note. `Happy` is a common trick: the base `Animal` class makes every animal jump for joy a few times in place, leaning from side to side; the animals with a happy face (frog, capybara, cat, snake, panda, Nolu, Muchi, Sobaka-belobaka) show it, and Nolu also waves its arms. `ParrotPerch` is the parrot's trick: it flies to the top frame of the nearest window shown on the screen, perches on it with its feet on the frame and stays there, the next tricks and the chase start from the window; the windows come from `Abstractions/IWindowsList`, which the chase service refreshes every couple of seconds while chasing is paused, skipping the windows of its own process (the animal window would always be the nearest one), and the trick is skipped when there are no windows.
- The simulator can also turn a chase into a pounce chase, set up by `AnimalSimulatorOptions.Pounce` (`PounceOptions`). The cat and Muchi have it with a chance of one in four, rolled each time a chase starts: the animal runs as usual, slows down to a sneak when close, stops a leap away from the cursor and waits for it to stay still, then plays its hunt trick (`CatHunt` or `MuchiHunt`) and, between the take-off and landing points of that trick, leaps so that its front paws land on the cursor. If the cursor gets away before the leap, the animal gets up and chases it again; pausing or dragging cancels the pounce chase. The pounce draws the same hunt animation as the pause-mode trick, only the window moves during the leap. This is the only time the animal window covers the cursor; it stays there until the cursor moves away.
- `Controls/AnimalView` draws the animal in a 100x100 design space scaled to the window, animating its body, face and other features.
- `Animals/AnimalStyle` holds the drawing style shared by all animals: the near-black ink and width of the outlines and the pink of the cheeks. The animals drawn with simple shapes (cat, dog, pig, parrot, snake, panda) use it, so they match the animals drawn from SVG artwork (Muchi, Nolu, frog, capybara, Sobaka-belobaka). The artwork of Sobaka-belobaka is converted from its SVG poses into `Animals/SobakaBelobakaArtwork` as whole layered parts (tail, legs, paw, face), so its poses are switched and its parts moved rather than drawn from simple shapes. `Animal.DrawGlossyEye` draws the common big eye with a large pupil and two highlights. The animals drawn from SVG artwork are laid out in the coordinates of their artwork and draw through `Animals/ArtSpace`, which scales the shapes and the pens down to the design space once, when they are created, and converts the transforms, ellipses and rectangles written in the art coordinates when drawn. Drawing the large artwork shapes under a scaling transform that changes every frame makes Skia on the GPU keep allocating memory (issue #3).
- From December 15 to January 14 (`Models/ChristmasSeason`, by the local date) every animal wears a red Christmas hat, unless the "Christmas hat" option is turned off. The window sets `Animal.WearsChristmasHat` when the settings are applied and checks the date again every minute, so the hat is put on and taken off around midnight. In DEBUG builds the season is not checked, the hat is worn all year while the option is on. The hat itself is drawn by `Animals/ChristmasHat`; each animal puts it on its head with `Animal.DrawChristmasHat` under the transforms of the head, so the hat follows the head in every pose, trick and sleeping animation. The hat is placed low enough to stay inside the window at the top of the highest jump.
- The drawing code avoids the operations that are expensive for Skia on every frame. Markings that would be clipped to a shape, like the parrot's wing bands or a tongue inside a mouth, are cut to it once with `Animal.ClipTo` and `Animal.ClipStrokeTo` rather than drawn under `PushGeometryClip`. The "zzz" of a sleeping animal fades with pens of a translucent color rather than with `PushOpacity`, which renders offscreen. Shapes that move are not built on every frame: the cat's tail shapes are made for a fixed number of phase steps and reused. The snake's body is the only shape built per frame, as one geometry of round capped segments rather than a line per segment.

## Limitations

- On a native Wayland session without XWayland the global cursor position is not available, so the cat follows the pointer only while it is over the cat window.
- On Wayland compositors other than KWin and GNOME Shell the windows list contains the XWayland (X11) windows only. On macOS window titles are read only with the Screen Recording permission; without it the application name is returned instead.
- The cat window is a small rectangle; clicks inside the box but outside the drawn cat are captured by the window.
