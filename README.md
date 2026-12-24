<p>
  <a href="https://deanthecoder.github.io/SmashVision/"><img src="https://img.shields.io/badge/%E2%96%B6%20Play%20in%20your%20browser-ff8426?style=flat" alt="Play SmashVision in your browser"></a>
  <a href="https://x.com/deanthecoder"><img src="https://img.shields.io/twitter/url/https/twitter.com/deanthecoder.svg?style=social&amp;label=Follow%20%40deanthecoder" alt="Follow @deanthecoder on X"></a>
  <a href="https://github.com/DeanTheCoder/SmashVision/stargazers"><img src="https://img.shields.io/github/stars/DeanTheCoder/SmashVision?style=social&amp;label=Star" alt="Star SmashVision on GitHub"></a>
  <a href="https://github.com/DeanTheCoder/SmashVision/releases/latest"><img src="https://img.shields.io/badge/Releases-24292f?logo=github&amp;logoColor=white" alt="SmashVision releases"></a>
</p>

# SmashVision

**You're live. For now.**

The announcer's just introduced you as “fresh meat” and the crowd's gone wild. Probably best to keep moving.

SmashVision is my take on the twin-stick arcade shooter *Smash TV*. Pick a route through the TV studio, grab as much cash as you can and try to leave with the same number of limbs you came in with.

**Play with a gamepad, keyboard and mouse, or just the keyboard.** If you've got a twin-stick controller, give that a go first.

![A burst of shots lights up the arena as enemies pour through the doors](img/arena.png)

## What I added

- **Extra weapons.** Bounce shots off the walls with Ricochet or fire a stream of Seekers that curve towards enemies in your sights. Pick up the same weapon twice and the ammo stacks.
- **An Upgrade Station.** Spend the chips you collect on the way to the boss. There's a good reason to brave the mob for that last pickup.
- **Damage that sticks around.** Bullets tear chunks out of the wall panels. Sparks fly, scorch marks build up and bits of the studio end up all over the floor.
- **A bit of perspective.** Watch the tops of the walls as you move from one side of the room to the other. You can see further down the inside of the opposite wall.
- **Fog and lighting.** Run through the fog rolling in from an open door and you'll leave a wake. Gunfire lights up the metalwork and moving spotlights catch dust in the air.
- **Particle effects.** Smoke, flying debris and an entirely reasonable amount of blood. Try picking up a smart bomb in a crowded room.

## Is it worth going back for that chip?

About halfway through each room before the boss, a golden chip drops. Grab it and you'll get a visit to the **Upgrade Station** when you leave.

There are six chips on each route. Spend three on fire rate and you can fire 50% faster. You can also upgrade your armour, movement speed, ammo capacity and pickup magnet three times each.

Or spend one chip on a **permanent drone**. It picks its own targets and fires when you do. You can only install one, but a temporary drone can join it and fire independently. At most one temporary drone pickup drops per room.

![The Upgrade Station showing a single drone slot and three slots for each other upgrade](img/upgrade.png)

Upgrades last until you lose your last life. Choose **Continue** and you get three more lives in the same room. Your score and stats reset, but any damage you've dealt to the boss sticks.

Finish the circuit or choose **No** at the Continue prompt and you'll get to enter your initials if you made the top eight.

## How to play

[Play in your browser](https://deanthecoder.github.io/SmashVision/) or [download SmashVision for Windows, Mac or Linux](https://github.com/DeanTheCoder/SmashVision/releases/latest).

- **Browser** — Click **Play** to enable sound. Use a keyboard and mouse or a standard gamepad.
- **Windows x64** — Run the installer or extract the portable ZIP.
- **Mac** — Choose the Apple silicon or Intel disk image and drag SmashVision into Applications.
- **Linux x64** — Extract the archive and run `./SmashVision` from the extracted directory.

Choose Easy, Normal or Hard with Left and Right, then press Enter, click **Start Game** or press the bottom face button on your gamepad.

You can plug in a controller while the game is running. Any twin-stick gamepad recognised by SDL should work. Generic USB controllers can also use the basic joystick controls, though button layouts may vary.

| Action | Controls |
|---|---|
| Move | Left stick, D-pad or W A S D |
| Aim and fire | Push the right stick, hold the left mouse button or use the arrow keys |
| Choose an upgrade | Up and Down, then the bottom face button or Enter, or click the upgrade |
| Pause | P or the controller's Start button |
| Return to the title | Esc, then confirm |
| Full screen | Alt+Enter, or Command+Enter on Mac |
| CRT effect | F2 |

Leave the title screen alone for a few seconds to see the high scores and a demo. The top eight scores last until you close the game.

### If macOS blocks SmashVision on first launch

Only follow these steps if you downloaded SmashVision from [this project's GitHub Releases](https://github.com/DeanTheCoder/SmashVision/releases/latest) and trust the download.

1. Try opening SmashVision from **Applications**.
2. If macOS can't verify the developer or check the app for malicious software, dismiss the alert.
3. Go to **System Settings → Privacy & Security**. Under **Security**, click **Open Anyway** for SmashVision, then confirm and authenticate if prompted.

If macOS says the app **is damaged** or **will damage your computer**, leave it closed. See [Apple's guide to opening apps safely](https://support.apple.com/en-gb/102445).

## Under the bonnet

I wrote SmashVision in C# with [DTC.Core](https://github.com/DeanTheCoder/DTC.Core) and Avalonia. The game draws into a 400 × 256 frame before the CRT effect goes on. Press F2 to see the difference.

## A couple of my other projects

[Disabuse](https://github.com/DeanTheCoder/Disabuse) is my take on the shareware levels of *Abuse*. Some of the smoke and lighting effects in SmashVision started life in those corridors.

[Golden Axe](https://github.com/DeanTheCoder/GoldenAxe) started out as a screensaver. I got a bit carried away and ended up making the whole game playable.

<p>
  <a href="https://github.com/DeanTheCoder/Disabuse"><img src="https://raw.githubusercontent.com/DeanTheCoder/Disabuse/main/img/floor.webp" width="48%" alt="The floor explodes in Disabuse"></a>
  <a href="https://github.com/DeanTheCoder/GoldenAxe"><img src="https://raw.githubusercontent.com/DeanTheCoder/GoldenAxe/main/img/dragon-ride.webp" width="48%" alt="Tyris rides a fire-breathing dragon in Golden Axe"></a>
</p>

## About this project

This is a personal, non-commercial project created for educational purposes and out of a lifelong appreciation for the original arcade game.

### A little help from AI

I used OpenAI Codex to help build parts of SmashVision. It came in particularly handy when I wanted to reuse code I'd written for earlier games. I'd already got some rather nice explosions working in [Disabuse](https://github.com/DeanTheCoder/Disabuse), for example, and Codex helped me adapt the particle effects for a top-down arena.

## Sound credits

I reused some of the sounds from [Disabuse](https://github.com/DeanTheCoder/Disabuse#credits). The factory ambience includes two slowed, filtered and crossfaded excerpts of [Construction site by newlocknew](https://freesound.org/people/newlocknew/sounds/880644/) over a turbine hum. The recording is licensed under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).
