# Beginner's Setup Guide: from zero to playing Urban Jump

This guide assumes you have **never used Unity before**. It explains each step in plain words,
says what you should see, and covers what to do if something looks different.

Set aside about **1 to 2 hours** the first time. Most of that is waiting for downloads. After
the first time, opening the game takes about a minute.

> **How to read this guide**
> - **Bold text** is something you click, or a name you will see on screen.
> - `Text like this` is something you type, or a file or folder name.
> - "Menu > Item" means: click **Menu** at the top of the window, then click **Item** in the list
>   that drops down.
> - Every step ends with **✅ You should now see…** so you can check you're on track.

---

## Contents

1. [What you need before you start](#1-what-you-need-before-you-start)
2. [A few words you'll see (mini dictionary)](#2-a-few-words-youll-see-mini-dictionary)
3. [Step 1: Download the project files](#step-1-download-the-project-files)
4. [Step 2: Install Unity Hub](#step-2-install-unity-hub)
5. [Step 3: Install the Unity Editor (version 6)](#step-3-install-the-unity-editor-version-6)
6. [Step 4: Add the project to Unity Hub](#step-4-add-the-project-to-unity-hub)
7. [Step 5: Open the project for the first time](#step-5-open-the-project-for-the-first-time)
8. [Step 6: Turn on the new input system (if asked)](#step-6-turn-on-the-new-input-system-if-asked)
9. [Step 7: Get to know the Unity window](#step-7-get-to-know-the-unity-window)
10. [Step 8: Run the HDRP Wizard](#step-8-run-the-hdrp-wizard)
11. [Step 9: Build the game with one click](#step-9-build-the-game-with-one-click)
12. [Step 10: Open the level and press Play](#step-10-open-the-level-and-press-play)
13. [Step 11: How to play](#step-11-how-to-play)
14. [Step 12: Stopping, saving and coming back later](#step-12-stopping-saving-and-coming-back-later)
15. [Step 13: Changing how the movement feels (optional)](#step-13-changing-how-the-movement-feels-optional)
16. [Troubleshooting](#troubleshooting)
17. [Quick checklist](#quick-checklist)

---

## 1. What you need before you start

| Thing | Why | Minimum | Better |
|---|---|---|---|
| A computer running **Windows 10/11 (64-bit)** or **macOS** | Unity runs on these | — | Windows 10/11 |
| A **graphics card** (GPU) | The game uses high-end lighting (HDRP) | Any dedicated GPU from about 2017 onward, or a recent Apple Silicon Mac | NVIDIA GTX 1660 / AMD RX 5600 or better |
| **Memory (RAM)** | Unity uses a lot | 8 GB | 16 GB or more |
| **Free disk space** | Unity is big, and so is the project's cache | 20 GB | 40 GB |
| **Internet** | To download Unity and the project's add-on packages | Any broadband | — |
| A **mouse** | A trackpad works, but aiming is much harder | — | A real mouse, or an Xbox/PlayStation controller |
| A free **Unity account** | Unity Hub asks you to sign in | — | — |

> 💡 **Example:** A laptop with an "Intel UHD Graphics" chip and no other graphics card *may*
> run it, but slowly. That's okay: there's a low-quality mode (the **F2** key) for that.

---

## 2. A few words you'll see (mini dictionary)

You don't need to memorise these. Come back here if a word confuses you.

| Word | What it means in plain English |
|---|---|
| **Unity** | The program used to make and run the game. Think of it as a workshop for games. |
| **Unity Hub** | A small launcher app. It installs Unity and keeps a list of your projects, like a library shelf. |
| **Unity Editor** | The main Unity program (the workshop itself). The Hub opens it for you. |
| **Project** | The folder that holds the whole game: code, settings and so on. Urban Jump is one project. |
| **Scene** | One "map" or "level" inside the project. Urban Jump has two: `Level1` and `TestCourse`. |
| **HDRP** | "High Definition Render Pipeline", Unity's high-quality graphics system. It makes the fog, clouds and lighting look realistic. |
| **Package** | An add-on that Unity downloads automatically, like an app update. |
| **Input System** | The add-on that reads your keyboard, mouse and controller. |
| **Play mode** | When you press the ▶ Play button, the game runs inside the editor. Press it again to stop. |
| **Console** | A message window. Red messages are errors, yellow are warnings, white are information. |
| **Inspector** | A panel that shows the settings of whatever you've clicked on. |
| **Asset** | Any file inside the project: a texture, a material, a scene, a settings file. |
| **Branch** | A separate version of the code on GitHub. Ours is called `claude/modest-rubin-i786g5`. |

---

## Step 1: Download the project files

The game lives on GitHub (a website that stores code).

1. Open your web browser and go to **https://github.com/swc0de/Urban-Jump**.
   - If you see "404 – page not found", the repository is private. **Sign in** to GitHub (top
     right) with an account that has access, then reload the page.
2. Near the top left, above the list of files, there's a button showing a **branch name**
   (it might say `main` or `claude/modest-rubin-i786g5`). Click it.
3. In the list that appears, click **`claude/modest-rubin-i786g5`**.
   - ✅ The button now shows `claude/modest-rubin-i786g5`, and you can see the folders `Assets`,
     `Packages` and `ProjectSettings`, and the files `README.md` and `BEGINNERS_SETUP.md`.
4. Click the green **`<> Code`** button, then **Download ZIP** at the bottom of the box that pops up.
5. When the download finishes, find the ZIP file (usually in your **Downloads** folder).
6. **Unzip it:**
   - **Windows:** right-click the ZIP → **Extract All…** → **Extract**.
   - **Mac:** double-click the ZIP.
7. **Move the unzipped folder somewhere simple**, and rename it to `UrbanJump`.

   > 💡 **Example of a good location:**
   > - Windows: `C:\Games\UrbanJump`
   > - Mac: `/Users/yourname/Games/UrbanJump`
   >
   > ⚠️ **Avoid:** folders inside OneDrive, iCloud Drive, Dropbox or Google Drive (syncing
   > fights with Unity), and very long paths such as
   > `C:\Users\Me\Downloads\Urban-Jump-claude-modest-rubin-i786g5\Urban-Jump-claude-modest-rubin-i786g5`.
   > Unzipping on Windows sometimes creates **a folder inside a folder with the same name**.
   > Open it until you find the folder that **directly** contains `Assets`, `Packages` and
   > `ProjectSettings`. **That** is the project folder.

✅ **You should now have** a folder (for example `C:\Games\UrbanJump`) which, when you open it,
directly contains:

```
UrbanJump/
├── Assets/
├── Packages/
├── ProjectSettings/
├── .gitignore        (may be hidden; that's fine)
├── BEGINNERS_SETUP.md
└── README.md
```

> 🧑‍💻 **If you already use Git**, you can do this instead of the ZIP:
> ```bash
> git clone -b claude/modest-rubin-i786g5 https://github.com/swc0de/Urban-Jump.git UrbanJump
> ```

---

## Step 2: Install Unity Hub

1. Go to **https://unity.com/download**.
2. Click the download button for your system (Windows or Mac).
3. Run the installer you downloaded and click **Next / Agree / Install** until it's done. The
   default options are fine.
4. Open **Unity Hub** (it may open by itself).
5. It will ask you to **sign in**. Click **Sign in**, and either log in or click **Create account**
   (it's free).
6. If it asks about a **licence**, choose **Get a free personal licence** (sometimes called
   "Unity Personal"). This is free for individuals and small teams.

✅ **You should now see** the Unity Hub window, with **Projects**, **Installs** and **Learn** on
the left.

---

## Step 3: Install the Unity Editor (version 6)

The project was made with **Unity 6 LTS**. "LTS" means "Long Term Support", the stable version.
The exact version it was made with is **6000.0.58f1**. Any version that starts with **6000.0.**
will work.

1. In Unity Hub, click **Installs** on the left.
2. Click **Install Editor** (top right).
3. On the **Official releases** tab, find **Unity 6** with a label like **LTS**, and a version
   number starting with `6000.0.` (for example `6000.0.58f1`). Click **Install** next to it.

   > ⚠️ Don't pick `6000.1`, `6000.2` or newer "Unity 6.x" versions, and don't pick a
   > **2022** or **2021** version. Stick to **`6000.0.something`**.
   >
   > If you can't find `6000.0` in the list, open the **Archive** tab (or go to
   > https://unity.com/releases/editor/archive), find **6000.0.58f1**, and click
   > **Install** / **Unity Hub**.

4. The next screen lists **modules** (extras). You **don't need any** to play the game.
   - **Windows:** you can tick **Microsoft Visual Studio Community** if you'd like a code editor
     later. It's optional.
   - Click **Continue** / **Install**. Accept any licence boxes.
5. Wait. It downloads several gigabytes, which can take **20–60 minutes**. A progress bar appears
   under **Installs** (or the download icon at the top).

✅ **You should now see** the version (for example **6000.0.58f1**) listed under **Installs**,
with no progress bar.

---

## Step 4: Add the project to Unity Hub

1. In Unity Hub, click **Projects** on the left.
2. Click the small arrow next to **Add** (top right) and choose **Add project from disk**.
   (On some Hub versions it's just **Open** or **Add**.)
3. Browse to your project folder (for example `C:\Games\UrbanJump`). Select the folder that
   **directly contains** `Assets`, `Packages` and `ProjectSettings`.
   - Don't open the `Assets` folder itself: select the folder **one level above** it.
4. Click **Open** (Mac) or **Select Folder** / **Add Project** (Windows).

✅ **You should now see** **UrbanJump** in the Projects list.

> 🟡 **If there's a yellow ⚠ warning icon next to the version number**, the Hub can't find the
> *exact* version (6000.0.58f1). That's fine if you installed another `6000.0.x`:
> 1. Click the version number shown on the project's row.
> 2. Pick the `6000.0.x` version you installed.
> 3. Click **Open with 6000.0.x** (or **Change version**). If it asks
>    "Do you want to upgrade the project?", click **Change Version** / **Continue**. A small
>    upgrade inside 6000.0 is safe.

---

## Step 5: Open the project for the first time

1. In the **Projects** list, click **UrbanJump**.
2. Unity opens a loading window. **The first time takes a while (5 to 20 minutes).** Unity is:
   - downloading the packages (HDRP, Input System and so on);
   - "importing" (preparing) everything;
   - compiling the game's code.

   This is normal. Leave it alone. Nothing in this project needs you to click anything during
   this part, except possibly the question in Step 6.

> 🟡 **If you see a box titled "Enter Safe Mode?"**, there's a code error. Click
> **Enter Safe Mode**, then see [Troubleshooting → Safe Mode](#safe-mode-or-red-errors-on-first-open).

✅ **You should now see** the big Unity Editor window, with several panels. It may look empty
(an empty grey or blue area). That's normal: we haven't built the level yet.

---

## Step 6: Turn on the new input system (if asked)

The game reads your keyboard, mouse and controller through Unity's newer **Input System**.
While the project opens, Unity may show a box like this:

> **Warning**
> This project is using the new input system package but the native platform backends for the
> new input system are not enabled in the player settings. This means that no input from native
> devices will come through.
> Do you want to enable the backends? Doing so will *RESTART* the editor.
>
> **[ Yes ]  [ No ]**

1. Click **Yes**.
2. Unity **closes and reopens itself**. Wait for it to finish loading again (usually 1–3 minutes).

✅ **You should now see** the Unity Editor again.

> 🟡 **If you never saw that box**, check the setting yourself:
> 1. At the top, click **Edit > Project Settings…**
> 2. On the left of the window that opens, click **Player**.
> 3. On the right, scroll down and click **Other Settings** to open it.
> 4. Keep scrolling until you find **Active Input Handling**.
> 5. If it says **Input Manager (Old)**, change it to **Input System Package (New)** (or
>    **Both**). Unity will ask to restart: click **Apply** / **Yes**.
> 6. If it already says **Input System Package (New)** or **Both**, you're fine. Close the window.

---

## Step 7: Get to know the Unity window

Take 30 seconds to find these areas. The guide refers to them by name. If one is missing, you
can open it from the **Window** menu at the top (for example **Window > General > Console**).

```
┌──────────────────────────────────────────────────────────────────────┐
│ File  Edit  Assets  GameObject  Component  Urban Jump  Window  Help  │  ← top menu bar
│                     ▶  ❚❚  ▶❚                                        │  ← Play / Pause / Step
├──────────────┬────────────────────────────────────┬──────────────────┤
│  Hierarchy   │     Scene  |  Game                 │    Inspector     │
│ (list of     │  (the 3D view / the game view)     │ (settings of the │
│  things in   │                                    │  selected thing) │
│  the level)  │                                    │                  │
├──────────────┴────────────────────────────────────┴──────────────────┤
│  Project  |  Console                                                 │
│  (your files: Assets folder…)  (messages & errors)                   │
└──────────────────────────────────────────────────────────────────────┘
```

| Panel | What it's for |
|---|---|
| **Top menu bar** | Where the **Urban Jump** menu appears (after Step 5 finishes) |
| **▶ Play button** | Starts and stops the game |
| **Hierarchy** | Everything inside the currently open level |
| **Scene** tab | A free-flying 3D view for editing (you won't need it to play) |
| **Game** tab | What the player sees when you press Play |
| **Inspector** | Settings for whatever you clicked |
| **Project** tab | Your files, like a file explorer |
| **Console** tab | Messages. Red = error, yellow = warning, white = info |

> 💡 **Tip:** if your layout looks different, click **Window > Layouts > Default** to reset it.

---

## Step 8: Run the HDRP Wizard

The HDRP Wizard checks your project's graphics settings and fixes anything that's wrong.

1. At the top, click **Window > Rendering > HDRP Wizard**.
2. A window called **HD Render Pipeline Wizard** opens. Near the top, make sure the **HDRP** tab
   is selected.
3. You'll see a list of checks, each with a ✔ (fine) or ✖ (needs fixing) next to it.
4. Click the **Fix All** button.
   - If it asks to **create** something (for example "Create One" for a default settings or
     resources asset), click **Create One** / **Yes** / **OK**.
   - If it asks to **restart the editor**, say yes and wait for Unity to reopen.
5. Wait until all (or nearly all) items show a green ✔.
   - A couple of items about **DXR / ray tracing** or **VR** may stay unticked. **Ignore those.**
     The game doesn't use them.
6. Close the Wizard window.

✅ **You should now see** mostly green ticks in the Wizard. In the Console there should be no
red messages. Yellow ones are okay.

---

## Step 9: Build the game with one click

The project ships with **no finished level files**. Instead, the code *builds* everything:
textures, materials, lighting and the level itself. You start that with one menu item.

1. Look at the **top menu bar**. You should see a menu called **Urban Jump** (between the
   standard menus).
   - If it's **not there**, see
     [Troubleshooting → "Urban Jump" menu is missing](#the-urban-jump-menu-is-missing).
2. Click **Urban Jump > Build Everything**.
3. Progress bars appear: "Board-formed concrete", "Floor concrete" and so on. **Wait 1 to 5
   minutes.** Don't click inside Unity while they run.
4. When it's done:
   - Unity opens **Level 1** automatically.
   - The **Console** shows a white message starting with:
     `[UrbanJump] Done. Level 1 is open: press Play.`

✅ **You should now see** buildings and a blue sky in the **Scene** view (that's the bright
*test lighting*: press **F3** while playing to see the real stormy look), and a long list
of objects in the **Hierarchy**.

This step created new folders under `Assets/UrbanJump/` in the **Project** tab:

| Folder | What's in it |
|---|---|
| `Scenes` | `Level1` and `TestCourse`, the two playable maps |
| `Settings` | `MovementSettings`, the tuning file for how the player moves (Step 13), plus the graphics settings and the lighting/colour profiles (`Settings/Volumes`) |
| `Materials`, `Textures`, `Generated` | Look files and level meshes the code generated |

> 💡 You only need to do this step **once**. Next time, just open the scene (Step 10).
> Running it again is safe. It rebuilds everything but **does not** reset your movement
> settings.

---

## Step 10: Open the level and press Play

1. In the **Project** tab (bottom), open these folders by double-clicking:
   **Assets** → **UrbanJump** → **Scenes**.
2. **Double-click `Level1`** to open it. (It may already be open after Step 9. The scene name is
   shown at the top of the **Hierarchy**.)
   - Prefer **`TestCourse`** for practice. It's a grey practice area with every type of jump,
     wall and ledge.
3. **Optional but recommended:** make the game fill the editor when it runs.
   1. Click the **Game** tab.
   2. In the Game tab's thin toolbar, find the dropdown that says **Play Focused** (or
      **Play Unfocused**) and change it to **Play Maximized**. On some versions there's a
      **Maximize On Play** button instead: click it so it's highlighted.
   3. In the same toolbar there's a resolution dropdown (it may say **Free Aspect**). Choose
      **Full HD (1920x1080)** or **16:9**.
4. **Press the ▶ Play button** at the top centre of the window.
5. **Click once inside the Game view.** This "captures" the mouse so you can look around.
   Unity also needs the window to be focused to read your keys.

✅ **You should now see** a first-person view standing on a rooftop under a blue sky, with arms at the
bottom of the screen and a timer at the top right showing `00:00.000`.

The **timer starts the moment you press a movement key**. Just looking around doesn't start it.

> ⏹ **To stop playing**, press **Esc** to get the mouse back, then click the **▶ Play** button
> again (it's blue while playing). **Do this before you edit anything.**

---

## Step 11: How to play

### Controls

| What | Keyboard & mouse | Xbox / PlayStation controller |
|---|---|---|
| Walk / run | **W A S D** (or arrow keys) | Left stick |
| Look around | Move the **mouse** | Right stick |
| Jump | **Space** | **A** / **✕** (or right bumper) |
| Crouch / slide / roll | **Left Ctrl** or **C** | **B** / **○** (or left bumper, or click the right stick) |
| Restart the run | **R** | **View** / **Share** button |
| Show the debug info panel | **F1** | — |
| Switch to low quality (more FPS) | **F2** | — |
| Bright blue-sky test lighting on/off | **F3** | — |
| Show/hide your best-run ghost | **G** | — |
| Free the mouse | **Esc** (click the game to recapture it) | — |

> 💻 **Laptop tip:** if **F1**, **F2** or **F3** turns on a laptop feature (brightness, volume) instead,
> hold the **Fn** key while pressing them (for example **Fn + F1**).

### The moves, with examples

- **Running:** you have no sprint key. Keep running in a straight line and you speed up for
  about 1.5 seconds. Keep that speed for bigger jumps.
- **Jumping:** tap **Space** for a small hop, hold it for a full jump. You can still jump a
  split second after running off an edge, and pressing slightly early before landing also counts.
- **Sliding:** while running fast, press **Ctrl**. You slide low and fast. Slides **speed up
  going downhill**.
  > *Example:* the plaza at the start has a low concrete beam. Run at it and press **Ctrl** just
  > before it to slide underneath.
- **Slide-jump:** while sliding, press **Space** to leap out and keep your speed.
- **Wall-run:** run alongside a wall, jump towards it at a **shallow angle** (mostly forward, a
  little towards the wall), and **keep holding W**. You run along the wall for up to 1.5 seconds
  and the camera tilts. Press **Space** to jump off.
  > *Example:* at the end of the narrow ledge in zone 2, the ledge stops but the big wall on your
  > **right** keeps going. Jump forward and slightly right, hold **W**, and you run along the
  > wall to the balcony ahead.
- **Wall-kick:** jump straight **at** a wall and press **Space** again when you touch it. You
  bounce up and back. This works once per jump.
- **Climbing (mantle):** run or jump into a ledge up to about head height. The arms grab it and
  you pull yourself up automatically.
- **Vaulting:** run fast at a low, thin wall (about waist height). You hop over it without
  losing speed.
- **Rolling:** when you drop from high up (about 4 m or more), **hold Ctrl as you land**. You
  roll and keep your speed. Without the roll, you stumble and slow down.

### Goal

Get from the stormy rooftop, through the tunnel into the night, across the floating pillars to
the **floodlit monolith** at the end. The timer stops when you reach it and saves your **personal
best (PB)**.

- **Fall off?** You go back to the last **checkpoint** and the timer keeps running.
- **Want a clean attempt?** Press **R** to restart instantly from the beginning.
- **Shortcuts:** there are three hidden faster routes. The README describes them, if you want
  spoilers.

---

## Step 12: Stopping, saving and coming back later

- **Stop playing:** press **Esc**, then click **▶** at the top.
- **⚠ Changes made *while playing* to things in the Hierarchy are thrown away when you stop.**
  That's normal Unity behaviour. The **MovementSettings** file (Step 13) is the exception: changes
  to it are kept.
- **Save:** press **Ctrl + S** (Windows) or **Cmd + S** (Mac), or use **File > Save**. You don't
  need to save just to play.
- **Quit:** **File > Exit** (Windows) or **Unity > Quit** (Mac). If it asks "Save changes?" and
  you didn't mean to change anything, click **Don't Save**.
- **Next time:**
  1. Open **Unity Hub**.
  2. Click **UrbanJump**.
  3. Wait about a minute.
  4. In the **Project** tab, double-click **Assets > UrbanJump > Scenes > Level1**.
  5. Press **▶**.

  You **don't** need to redo Steps 6–9.

---

## Step 13: Changing how the movement feels (optional)

Every number that controls the movement (speed, jump height, wall-run time and so on) lives in
**one file**, and you can change it **while playing**.

1. In the **Project** tab, go to **Assets > UrbanJump > Settings**.
2. Click **MovementSettings** once (single click).
3. The **Inspector** (right side) now shows lots of numbers in groups: **Capsule**, **Ground locomotion**,
   **Air**, **Jump**, **Slide**, **Wall-run**, **Wall kick-off**, **Mantle & vault**, **Landing** and **Camera**.
4. **Hover your mouse over any setting name** to see a tooltip explaining it.
5. Press **▶ Play**, and change values while you play. The change applies straight away.
   - To edit a number while playing: press **Esc** to free the mouse, then either click the
     number and type a new one, or click-and-drag left/right on the setting's **name** to slide
     the value.
   - Click back into the Game view to keep playing.

### Three easy experiments

| Try this | Change | From → To | What you'll feel |
|---|---|---|---|
| **"I want floatier jumps"** | `Time To Apex` | `0.38` → `0.42` | You hang in the air longer |
| **"I lose speed too fast"** | `Overspeed Decay` | `5` → `3` | Speed from slides and wall-jumps lasts longer |
| **"Wall-runs end too soon"** | `Wall Run Max Duration` | `1.5` → `2.0` | Longer wall-runs |

> 🔁 **Made a mess?** In the **Inspector** with MovementSettings selected, click the **⋮** (three
> dots) or gear icon in the top-right of the Inspector and choose **Reset**. Every value goes back
> to default.

> 🖱 **Mouse too fast or slow?** Change `Mouse Sensitivity` in the **Camera** group. The default
> is `0.08`; try `0.05` for slower or `0.12` for faster.

The main **README.md** has full tables of every setting and the reasoning behind the defaults.

---

## Troubleshooting

### Safe Mode or red errors on first open

**What it looks like:** a box saying **"Enter Safe Mode?"**, or red lines in the **Console**.

1. Click **Enter Safe Mode** (or just look at the Console).
2. In the **Console** tab, click the **first** red line. The full message appears at the bottom
   of the Console.
3. Common causes:
   - **"The type or namespace name 'InputSystem' could not be found"**: the packages didn't
     finish downloading. Check your internet connection, then click **Window > Package Manager**
     and wait for it to finish, or close and reopen the project.
   - **Errors mentioning `HighDefinition` or `RenderPipelines`**: same cause. The HDRP package
     didn't download. Same fix.
   - **Anything else**: copy the message (right-click it → **Copy**) and send it to whoever gave
     you the project.
4. After fixing, click **Exit Safe Mode** at the top of the window.

### The "Urban Jump" menu is missing

The menu only appears when the code compiles without errors.

1. Open the **Console** (**Window > General > Console**).
2. If there are **red** messages, see [Safe Mode or red errors](#safe-mode-or-red-errors-on-first-open).
3. If there are none, Unity may still be working. Look for a spinning icon in the **bottom-right
   corner** of the window and wait for it to stop.
4. Still missing? Click **Assets > Refresh** (or press **Ctrl + R** / **Cmd + R**).

### Everything is bright pink / magenta

Pink means "this material doesn't know how to draw itself". It nearly always means HDRP isn't
switched on.

1. Do **Step 8** (HDRP Wizard → **Fix All**) again.
2. Then run **Urban Jump > 1. Setup Project**, followed by **Urban Jump > 2. Generate Assets**.
3. Check **Edit > Project Settings > Graphics**. At the top, **Default Render Pipeline** should
   show an asset (not "None"). If it's None, run the Wizard again.

### The screen is completely black, or blindingly white

The real storm and night lighting is still being tuned. For now the game starts in **test
lighting** (a plain blue sky with bright sunshine) so you can see what you're doing.

- Press **F3** while playing to switch between the test lighting and the real look (a stormy,
  rainy day that turns to night after the tunnel).
  Your choice is remembered.
- If you built the level before the test lighting was added and don't see a blue sky, download
  the latest version of the project (Step 1), replace the old `Assets` folder, and run **Urban
  Jump > Build Everything** again.

If the **real** look (F3 off) is too dark or too bright:

1. Stop playing.
2. In the **Hierarchy**, click the small arrow next to **Volumes** to open it, then click
   **Volume_Storm** (or **Volume_Night** if the problem is in the night part of the level).
3. In the **Inspector**, find the **Exposure** section (click its title to expand it). **Compensation** starts at `0`
   (storm) or `-0.8` (night). **Raise it** by 1 or 2 (for example `0` → `1.5`) if it's too
   dark, or **lower it** (for example `0` → `-1`) if it's too bright. You can do this while
   playing and the change is kept.
4. Tell whoever gave you the project, so the default can be fixed.

### I can't look around / the keys do nothing

- **Click inside the Game view** once. Unity only reads input when the Game view is focused.
- Make sure you did **Step 6** (Active Input Handling = **Input System Package (New)** or **Both**).
- Make sure the game is actually running: the **▶** button should be blue.

### The game is slow or choppy

1. Press **F2** in-game to switch to low quality. This turns off volumetric fog and some shadows.
2. In the **Game** tab, set the resolution to **Full HD** or lower instead of **4K**.
3. Close other heavy programs: browsers with lots of tabs, video calls and so on.
4. Laptops: **plug in the charger**, and on Windows set the power mode to **Best performance**.
5. Press **F1** to see the frames-per-second (FPS) number in the debug panel.

### I fall straight through the floor at the start

Most likely the physics layers weren't created. Run **Urban Jump > Build Everything** again,
then reopen `Level1`.

### Yellow warnings in the Console

These are usually harmless. If you see ones that start with **`[HdrpBridge]`**, a small visual
feature (for example the dirt streaks on walls) couldn't be set up on your Unity version. The
game still runs. Mention them to whoever gave you the project.

### The Hub says "Project was created with a different version"

Pick any **6000.0.x** version you installed and click **Change Version** / **Continue**. See the
note at the end of Step 4.

---

## Quick checklist

Print this or keep it open:

- [ ] Downloaded the ZIP from the **`claude/modest-rubin-i786g5`** branch and unzipped it to a
      simple folder (Step 1)
- [ ] Installed **Unity Hub** and signed in (Step 2)
- [ ] Installed **Unity 6000.0.x LTS** (Step 3)
- [ ] Added the folder that directly contains `Assets` to the Hub (Step 4)
- [ ] Opened the project and waited for it to load (Step 5)
- [ ] Said **Yes** to enabling the new input backends, or set it manually (Step 6)
- [ ] **Window > Rendering > HDRP Wizard → Fix All** (Step 8)
- [ ] **Urban Jump > Build Everything** (Step 9)
- [ ] Opened **Assets/UrbanJump/Scenes/Level1** and pressed **▶**, then clicked in the Game
      view (Step 10)
- [ ] Have fun. Press **R** to restart and chase your personal best 🏁
