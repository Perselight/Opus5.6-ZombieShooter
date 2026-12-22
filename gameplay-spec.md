# Nightglass - Gameplay and feature specification

Nightglass is a single-player, first-person zombie sandbox for Windows, made in Godot. The player enters a quarantine facility with seven weapons, chooses the opposition and decides how to handle each encounter. A shot can push a walker back without stopping it, take away its ability to strike, or knock it down long enough for the player to move past it.

The two playable areas offer different experiences. **The Approach** puts the player under pressure from a group of hostile walkers. **Condition** pairs a passive target with hazards that can change how the player moves and handles weapons.

There is no campaign, score target, time limit or automatic wave progression. Clearing a room leaves it clear until the player replaces the walkers, restarts or changes areas. All weapons and upgrades are available from the outset.

## Contents

1. [Starting and controlling the game](#starting-and-controlling-the-game)
2. [The Approach](#the-approach)
3. [Condition](#condition)
4. [Movement and player condition](#movement-and-player-condition)
5. [Walker types and attacks](#walker-types-and-attacks)
6. [Weapons and handling](#weapons-and-handling)
7. [Weapon shop](#weapon-shop)
8. [Ammunition and armor](#ammunition-and-armor)
9. [Injuries and recovery](#injuries-and-recovery)
10. [Visual and audio feedback](#visual-and-audio-feedback)
11. [Live instruments](#live-instruments)
12. [Resets and persistence](#resets-and-persistence)

## Starting and controlling the game

Double-click [Play.cmd](./Play.cmd) to start. The game opens in a **2560 x 1440** window on the **Testing grounds** screen. Each area has an illustrated card, a description and a number. Condition is highlighted on first launch. Returning to this screen highlights the last area played.

### Menus and display

| Input | Action |
| --- | --- |
| Mouse and left click | Highlight and select a card, button or shop option. |
| Arrow keys or W, A, S, D | Navigate menus. On the area selector, move horizontally between choices or vertically between rows. |
| Tab | Advance to the next selectable item. |
| Enter, number-pad Enter or Space | Activate the highlighted choice. |
| 1 / 2 on the area selector | Enter The Approach / Condition directly. |
| C on the area selector | Open the Controls page. Back or Esc returns to the selector. |
| Esc on the area selector | Highlight Quit without immediately closing the game. |
| Esc during play | Pause. Press again to resume. The shop has its own Esc behavior. |
| F5 during play or pause | Restart the current room. |
| F10 | Toggle display synchronization (VSync). It starts off, with gameplay uncapped. |
| F11 | Switch between fullscreen and windowed play. Returning to windowed play restores 2560 x 1440. |

Losing window focus during play pauses the encounter. The pause menu offers **Resume**, **Restart room**, **Room select** and **Quit game**. The Approach also offers walker replacement controls. The scene remains visible behind the menu, and combat stops until play resumes.

### In-room controls

| Input | Action |
| --- | --- |
| Mouse | Look around and direct attacks. Look down to see the player's body and stance. |
| W, A, S, D | Move forward, left, backward and right relative to the view. |
| Hold Shift | Sprint while moving, when physically able. |
| Hold Ctrl | Crouch. Release to stand when there is room. |
| 1 through 7 | Select a weapon from the [equipment list](#weapons-and-handling). |
| Left click | Fire a gun or slash with the knife. Hold for sustained automatic fire. |
| Right click | Hold to aim a gun through its sights. With the knife, press to stab. |
| R | Reload the equipped firearm. |
| E | Open the weapon shop within reach of the counter in The Approach. |
| V | Cycle the type of the next walker group in The Approach. |
| Minus / Plus | Decrease or increase the next group size. The equals key and number-pad minus and plus also work. |
| Z | Replace the current walker group with the selected group. |
| F | Apply emergency care, once per encounter. |
| F1 | Show or hide the live instruments. |
| Hold Space / G with instruments open | Ask the subjects to flex their arms and legs / curl their fingers. |

The number keys change meaning with the screen. For example, **2** enters Condition from the selector, equips the .500 Magnum in a room and selects that revolver for adjustment in the shop.

## The Approach

The player starts at the marked end of an open quarantine hall facing three numbered shutters. The shop is on the left, within reach from the starting position. The opening group consists of an **armored walker on the left**, a **giant in the center** and a **runner on the right**.

The walkers pursue immediately. The player can retreat, change direction, move among them or use solid scenery for protection. The counter is not a permanent safe zone. Opening the shop pauses the encounter; leaving it resumes the threat.

### Choosing the next group

The upper-right display shows the **next group**, not a count of survivors. Its initial setting is **Mixed, 3**.

1. Press **V** to cycle through **Mixed, Standard, Armored, Giant, Runner**, then back to Mixed.
2. Use **Minus** and **Plus** to select **1 to 40** walkers. The count stops at either limit.
3. Press **Z** to replace the group. Changing the type or count alone never removes a live walker.

Mixed groups draw from all four types. A group of four includes one of each. Selecting a single type fills the entire group with that type. Larger groups occupy several rows, and replacement groups arrive at the opposite end of the hall from the player.

The same choices are available while paused through **Walker type**, **-**, **+** and **Spawn**. Spawning from pause resumes play. Replacement removes the previous walkers, their detached sections and loose fragments. It does not move the player, refill a gun, restore condition, renew emergency care or clean the room.

## Condition

The player starts facing three marked lanes. The central subject is a standard, unarmed walker with **100 condition**. It stands on the floor marker, reacts to impacts and may regain its footing, but it never pursues or attacks the player.

| Lane | What the player encounters | Consequence |
| --- | --- | --- |
| **A / Stride**, left | Two low moving pads approach from opposite sides. | Contact can impair one leg, then the other, changing a normal stride to a limp or crawl. |
| **B / Isolation**, center | A single subject between solid lane dividers, with a marked backstop. | The player can approach from different angles, change weapons and observe lasting injuries without being chased. |
| **C / Grip**, right | Two higher moving pads approach from opposite sides. | Arm contact can take away support for a weapon, force a change of hands or leave neither hand usable. |

The pads move in and out. A pad that connects changes color and retracts. It will not keep hitting the same person for standing in its path, but it can hit again after that person moves clear and returns. The affected side depends on which limb touches the pad.

There is no shop or group replacement in Condition. Firearm settings chosen in The Approach remain available here. Restarting restores the player and the single subject.

## Movement and player condition

### Movement and view

The player sees their hands, held weapon, torso and legs from first person. Walking produces a visible stride and slight head movement. A crouch lowers the view, a limp adds an uneven lean, and losing both legs' function brings the view close to the floor.

| Movement | Nominal speed | Restrictions and effects |
| --- | ---: | --- |
| Walk | 3.9 m/s | Normal movement in any direction. Diagonal movement gives no extra speed. |
| Sprint | 6.8 m/s | Requires movement and two functional legs. Unavailable while crouched, crawling or aiming a gun. Lowers the weapon. |
| Crouch | Up to 1.92 m/s | Hold Ctrl to stay low. The player cannot stand into an obstruction. |
| Limp | About half the usual pace | One impaired leg shortens the step on that side and prevents sprinting. |
| Crawl | Up to 1.16 m/s | Automatic when both legs are impaired. There is no separate prone toggle. |

Holding a gun's sights on target narrows the field of view from **76 to 54 degrees**, reduces looking sensitivity and reduces normal walking speed by **38%** at full aim. Aiming also reduces the visible kick of a shot. The knife has no sighted mode.

### Condition, restrictions and care

The player begins each encounter at **100 condition** with no restrictions. Damage has three distinct consequences:

- **Immediate loss** removes condition at the moment of contact.
- **Ongoing loss** continues after contact ends. Repeated injuries add to the loss per second.
- **Restrictions** describe which arms and legs no longer work normally. Remaining condition alone does not tell the player whether they can sprint or hold a weapon.

Walker blows knock the player back, shake the view and cause immediate and ongoing loss. They do not directly disable a particular limb. A pad contact in Condition costs **10 condition**, adds **0.73 condition per second** of loss and impairs the contacted limb.

The right hand normally holds the weapon. If the right arm fails, the player transfers the weapon to the left. Losing the support arm leaves the weapon in the working hand. One-handed firearm use has **24% more kick**. An impaired arm hangs loose. With both arms impaired, the player cannot use or switch weapons.

**Emergency care** becomes available when condition is draining. Press **F** to reduce the current drain by **80%**. For example, a loss of 1.00 per second becomes 0.20 per second. Care briefly lowers the weapon. It does not restore lost condition, repair a limb or prevent a later hit from adding fresh loss. It cannot be used a second time in the same encounter.

At **zero condition**, the current room restarts automatically. Falling out of the playable space also restarts the encounter.

## Walker types and attacks

Walkers are pale, faceless and unarmed. They have uneven strides, dragging feet, asymmetric reaches and tilted heads. They turn toward a moving player, adjust their pace as they close in and try to step around each other. They can also collide: a walker thrown backward can knock another off balance without a second shot. Fallen walkers and detached sections can get in the way.

### Variants

| Type | Recognition | Starting condition | Behavior |
| --- | --- | ---: | --- |
| Standard | Gray-green clothing | 100 | Baseline pace, reach and striking power. Also the passive subject in Condition. |
| Armored | Dark vest with a yellow chevron | 100 | Standard movement and strikes, with protection against direct torso hits. |
| Giant | Gold jacket, twice normal stature | 200 | Longer stride and reach, a slower swing and a stronger blow. Its size does not prevent critical injuries or loss of support. |
| Runner | Red jacket with white stripes | 100 | Closes distance at roughly twice standard pace, slows to plant its feet and attacks sooner. Each strike is lighter. |

### How a swing plays out

A walker needs to be upright, supported, facing the player and close enough to reach them. It raises a usable hand, draws it back, swings and recovers. The raised hand is the warning. Mere proximity does not deal damage, and one swing can hit only once.

The walker commits to the player's position at the start of the swing. Moving far enough sideways, backing away or reaching solid cover before contact can turn a committed swing into a miss. A fall, loss of balance or loss of the attacking arm can interrupt it. A walker can use its other arm on a subsequent attempt. With neither arm usable it can still approach, but cannot strike.

| Attacker | Approx. reach | Start to possible hit | Earliest next swing from start | Immediate loss | Added loss per second |
| --- | ---: | ---: | ---: | ---: | ---: |
| Standard or Armored | 1.36 m | 0.90 s | 2.30 s | 7.92 | 0.106 |
| Giant | 2.00 m | 1.27 s | 3.25 s | 11.20 | 0.149 |
| Runner | 1.36 m | 0.74 s | 1.89 s | 6.12 | 0.082 |

These are nominal values for an uninterrupted attack. A walker that has to turn, find its footing or close distance may take longer. Each walker attacks independently, so several can threaten the player at once.

## Weapons and handling

Each encounter begins with the **9 mm pistol** equipped and all six firearms fully loaded. The knife is available immediately. No pickups or purchases are required.

### Equipment list

Rates are shots per second, rounded where necessary. For single-shot guns, the rate is the upper limit for repeated clicks, not automatic fire. Reload times are for an uninterrupted reload.

| Slot | Weapon | Trigger | Full load | Base rate | Maximum rate | Reload |
| --- | --- | --- | ---: | ---: | ---: | ---: |
| 1 | 9 mm service pistol | Single shot | 15 | 6.25 | 12.50 | 1.36 s |
| 2 | .500 Magnum | Single shot | 5 | 2.44 | 4.88 | 2.06 s |
| 3 | 5000 Magnum | Single shot | 5 | 2.44 | 4.88 | 2.06 s |
| 4 | Knife | Slash or stab | No ammunition | - | - | - |
| 5 | AK-47 | Automatic | 30 | 10 | 20 | 1.78 s |
| 6 | AK-47 .50 | Automatic | 12 | 6 | 12 | 2.15 s |
| 7 | M249 | Automatic | 200 | 12.5 | 25 | 3.36 s |

### What distinguishes each weapon

- **9 mm:** The quickest gun to bring to the sights. The slide cycles on firing and locks back when empty. A reload exchanges the magazine and releases the slide if necessary.
- **.500 Magnum:** A silver, five-shot revolver with a much stronger shove and more pronounced kick. The cylinder rotates between shots and swings out for a full reload.
- **5000 Magnum:** A fictional reinforced revolver with dark metal and gold accents. It delivers ten times the .500 Magnum's impact at equal settings, not ten times its condition damage. It has the strongest recoil and is the only weapon that defeats the armored vest.
- **AK-47:** A fast automatic rifle with a curved magazine. The bolt cycles during fire. Reloading includes exchanging the magazine and working the bolt.
- **AK-47 .50:** A heavier, slower automatic variant with a smaller magazine and more impact per round. It does not bypass the vest.
- **M249:** A belt-fed machine gun with the largest ammunition supply and highest sustained firing rate. It takes longest to aim and reload. The feed cover opens, the box changes, the belt is seated and the cover closes before the weapon is ready again.

### Firing, switching and reloading

Each gun keeps its own remaining rounds and time between shots. Changing weapons does not refill a gun or allow it to fire early. Tap an automatic weapon's trigger for short fire or hold it to continue until released, interrupted or empty. A single-shot weapon needs a new click for each shot.

Shots travel along the player's current aim, out to **40 m**. The nearest obstruction matters. A nearer arm can take a hit intended for the chest. A later round aimed through an existing opening can pass through the empty space and hit something behind it.

Press **R** to refill a partially used or empty gun. There is no limited reserve ammunition supply. A full gun does not need a reload. An empty trigger gives a dry click; the player must reload or switch weapons. The ammunition count changes to full only when the reload finishes.

Sprinting and applying care prevent attacks and interrupt reloading. Switching to another weapon cancels the current reload or knife stroke. A gun cannot fire or be held on its sights during a reload.

### Knife

The knife works at roughly arm's length, within about one metre. Each click initiates one attack. The blade has to reach the target during the stroke; the target can move into or out of reach after the click. The first contact stops the stroke. A wall or vest can stop it before it reaches an exposed target.

| Attack | Input | Action | Impact | Time before another knife attack |
| --- | --- | --- | ---: | ---: |
| Slash | Left click | Sweeps across the view and cuts along the stroke. | 7 | 0.48 s |
| Stab | Right click | Reaches farther forward and concentrates the hit at the point. | 11 | 0.56 s |

The knife has no reload, ammunition choice or shop upgrades.

## Weapon shop

The shop is available only in **The Approach**. Press **E** at the starting position or within about **3.7 m** of the counter. The shop opens on the held firearm, or on the 9 mm if the player is holding the knife. The room stays paused throughout the visit.

All changes are free, reversible and specific to the selected firearm. The firearm list shows slot, name, capacity and ammunition type. The detail panel shows firing mode, current values, upgrade levels and the properties of the selected ammunition.

| Action | Mouse | Keyboard |
| --- | --- | --- |
| Select a firearm | Click its name. | 1, 2, 3, 5, 6 or 7. |
| Select a stat or ammunition row | Point to the desired control. | Up / Down or W / S. |
| Increase or decrease a stat | Click + or - on that row. | Right / Left or D / A. |
| Choose ammunition | Click Normal, Piercing or Explosive. | Move left or right on the ammunition row. |
| Restore this gun's defaults | Click **Reset gun**. | R. |
| Take the selected gun back into play | Click **Equip & return**. | E. |
| Leave with the previously held weapon | - | Esc. |

**Esc does not undo edits.** Changes apply immediately, including ammunition changes to a partly used gun. Neither equipping nor resetting a gun refills it. Resetting one gun returns its three stats to level 0 and its ammunition to Normal without changing the other guns.

### Upgrades

Each stat starts at level 0 and has five upgrade levels. Every step adds **20% of the original value**. Levels do not compound. The three settings can be mixed freely and do not change magazine capacity or reload duration.

| Level | 0 | 1 | 2 | 3 | 4 | 5 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Increase | 0% | 20% | 40% | 60% | 80% | 100% |
| Value relative to base | 1.0x | 1.2x | 1.4x | 1.6x | 1.8x | 2.0x |

- **Fire rate** changes how many shots the weapon can fire per second. It never turns a single-shot gun into an automatic.
- **Damage** increases the condition loss inflicted by a hit. There is no single guaranteed damage number per round: location, protection and the condition of the struck area matter.
- **Impact** changes how strongly a hit pushes the subject. It can increase piercing passes and increases explosive reach. A higher impact setting does not by itself grant armor penetration.

## Ammunition and armor

Each firearm has one active ammunition type. This is a choice, not a fourth upgrade track. All three choices use the gun's current settings and consume one round per shot.

### Normal

Normal rounds stop at the first subject or solid surface they strike. On a subject they can leave a localized depression, damage the struck area and cause a physical reaction. They do not automatically cut a passage through the target. Strong hits can still cause structural failure.

### Piercing

Piercing rounds can cross several subjects in a line. A successful pass leaves an entry, an exit and a visible channel between them. The round keeps **60% of its remaining force** after each pass. Later hits are weaker. Once the available passes are used, the round can strike the next subject but cannot pass through it.

A pass count is not a target count. For example, a base 9 mm piercing round can go through one walker and stop in a second. Solid scenery ends the shot regardless of unused passes. A protected vest can also end the shot.

### Explosive

Explosive rounds detonate on contact with a subject or solid scenery, including walls and floors. A direct impact delivers **five times the gun's current impact**. This is a force bonus, not a fivefold damage bonus.

- A direct hit removes material around the impact. A shallow hit leaves a curved recess, a deeper one can open both sides, and a large blast can remove whole body sections.
- Other walkers within the blast can take damage and be pushed away. Both effects weaken with distance, and solid cover blocks the blast. A nearby walker does not automatically receive the direct hit's cavity.
- The player does not take damage from these explosions.

### Impact reference

Impact is expressed in game units, not condition points. Each pair shows **level 0 / level 5** for the Impact upgrade.

| Firearm | Normal or initial piercing impact | Direct explosive impact |
| --- | ---: | ---: |
| 9 mm | 12.5 / 25 | 62.5 / 125 |
| .500 Magnum | 83 / 166 | 415 / 830 |
| 5000 Magnum | 830 / 1,660 | 4,150 / 8,300 |
| AK-47 | 27 / 54 | 135 / 270 |
| AK-47 .50 | 125 / 250 | 625 / 1,250 |
| M249 | 24 / 48 | 120 / 240 |

Each cell below shows **piercing passes / explosive radius in metres** at that Impact level. Only the selected ammunition's value applies. The radius describes the area of effect, not the width of the opening in a subject.

| Firearm | Level 0 | Level 1 | Level 2 | Level 3 | Level 4 | Level 5 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 9 mm | 1 / 0.46 | 1 / 0.49 | 1 / 0.52 | 1 / 0.54 | 1 / 0.56 | 2 / 0.58 |
| .500 Magnum | 3 / 0.87 | 4 / 0.93 | 4 / 0.98 | 4 / 1.02 | 4 / 1.06 | 5 / 1.10 |
| 5000 Magnum | 11 / 1.88 | 12 / 2.00 | 13 / 2.10 | 14 / 2.20 | 15 / 2.29 | 16 / 2.37 |
| AK-47 | 2 / 0.60 | 2 / 0.64 | 2 / 0.67 | 2 / 0.70 | 2 / 0.73 | 3 / 0.76 |
| AK-47 .50 | 4 / 1.00 | 5 / 1.06 | 5 / 1.12 | 5 / 1.17 | 6 / 1.22 | 6 / 1.26 |
| M249 | 2 / 0.58 | 2 / 0.61 | 2 / 0.65 | 2 / 0.67 | 2 / 0.70 | 2 / 0.73 |

### Armor rules

The armored walker's vest protects the **torso**, not the head or limbs. It stops direct torso damage from the knife and every firearm except the **5000 Magnum**, even at maximum upgrades and with Piercing or Explosive ammunition.

A blocked hit can still shove the wearer. It produces sparks, a metallic sound and an armor warning. A blocked piercing round does not continue into a walker behind the vest. A blocked explosive round still detonates and can affect nearby walkers. The vest does not grant general immunity to the surroundings.

## Injuries and recovery

Condition, balance and the ability to use an individual limb are separate. A walker with condition remaining may be unable to stand. A walker on the floor may still be able to get up. A walker with a disabled arm may still walk and strike with the other.

### Physical reactions

Impacts can turn the shoulders, swing an arm, buckle a leg, disturb a planted foot or throw the whole walker off balance. Direction, location, force and the walker's posture all matter. A second hit can change the direction of a fall already in progress.

A walker that can recover settles, gathers its feet under its body and rises through a crouch. It needs enough remaining support to stand. A recovered walker in The Approach resumes pursuit. The subject in Condition returns to standing without becoming hostile. Getting up does not restore lost condition or undo earlier injuries.

### Limb function

Each side has separate abilities to bend and straighten the elbow, close and open the hand, and bend and straighten the knee. Damage can take away one action while leaving its opposite available.

The failure threshold is **32.5% damage across any one cross-section of a muscle**. Repeated damage to the same patch counts only once. Damage at different heights does not add together as if it were one cut. A limb may remain attached but hang loosely, fail to grip or stop supporting weight.

Separation is different from loss of function. A limb can break away at a joint or partway along its length. If a blast removes the entire width of a section, the part below the gap falls away with any still-connected hand or foot. A partial opening that leaves support intact need not detach the limb. Losing leg support can permanently incapacitate a walker even before condition reaches zero.

Detached sections remain visible, can collide with other bodies and can be hit again. Hitting a detached section does not inflict a second injury on the walker it came from. A completely destroyed section no longer obstructs a shot or holds up another part.

### Internal condition

The heart, left lung, right lung, liver and brain have separate readings. These are stylized game rules, not a medical model.

| Reading | Consequence in play |
| --- | --- |
| Heart | A critical heart hit is immediately fatal. Reduced pumping also limits stamina. |
| Left and right lungs | Damage reduces breathing capacity. The two sides can be injured independently. Poor breathing makes it harder to sustain effort. |
| Liver | Damage accelerates ongoing condition loss. |
| Brain | Damage reduces coordination and control. Complete loss of function is fatal. |
| Stamina | Reflects how much effort the walker can sustain. It can recover when breathing and circulation permit. |

An internal injury can be more serious than the visible opening suggests. Conversely, a strong shove does not guarantee a fatal injury. Giants have more condition but remain subject to critical injuries.

### Reading a walker's state

| Status | Meaning |
| --- | --- |
| Standing | Upright and not currently closing in or striking. |
| Approaching | Moving toward the player. |
| Attacking | Committed to a swing, including its wind-up and recovery. |
| Down | Off balance or on the ground. Recovery may still be possible. |
| Knocked out | Temporarily unconscious, with a four-second countdown. A knockout is not a kill; waking does not guarantee the ability to stand. |
| Getting up | Attempting to regain footing. Another impact can interrupt the attempt. |
| Incapacitated | Permanently unable to resume activity in this encounter, despite having condition left. |
| Dead | Condition is depleted or a fatal injury has occurred. |

## Visual and audio feedback

### The room and the player

The facility uses numbered signs, illuminated lane markings, contrasting trim and floor rings to identify the areas and starting positions. The default play view keeps the center clear. The player can read movement and injury through the weapon position, visible limbs, changes in eye height, breathing and the way the view leans or jolts.

Footsteps vary with pace. Nearby walkers can be heard approaching. A swing has a distinct swish; a successful hit adds an impact sound and a visible reaction. Falling produces a heavier landing sound. Sprinting and ongoing condition loss make breathing more noticeable. Emergency care has its own confirmation sound.

### Weapons and visible damage

Gunfire produces a muzzle flash, brief local illumination, recoil and drifting smoke. Weapon families have distinct reports. Magazine changes, slide and bolt movement, revolver loading and the M249's feed cover have audible cues. A knife swing sounds different from blade contact. Shots against solid scenery leave impact marks. Explosions add a bright expanding flash, sparks and a blast sound.

Damage remains on the affected body part as it moves, falls or gets back up. Impacts can leave discoloration, dents, cuts, scattered fragments and blood. Blood can continue to drip from an injury, and drops leave wet marks on the floor.

- **Piercing channels** have glossy red inner surfaces and a clear line of sight through a successful exit.
- **Explosive cavities** have the same wet appearance. A shallow cavity has a visible bottom; a through-hole does not.
- **Overlapping openings** merge. A later shot can widen an earlier channel or open it into a blast cavity without leaving a divider between them. Removing the surrounding section removes that part of the opening too.
- **Heavy head impacts** from the .500 Magnum, 5000 Magnum and AK-47 .50 produce additional directional spray and a brief mist. Droplets can mark the floor, walls and nearby solid scenery.

## Live instruments

The **FPS counter** stays in the bottom-right corner during play and in menus. The room name and a short control reminder appear on entry. A small center dot is visible when the player can hold a weapon, except during reloads and sighted aiming.

Context prompts near the bottom of the screen identify the equipped weapon, remaining rounds, ammunition type, an empty gun, a blocked armor hit, the nearby shop or the availability of care. The knife prompt reminds the player which button slashes and which stabs. The Approach also keeps the pending walker type and count in the upper-right corner.

Press **F1** to show more information without pausing. Press it again to return to the minimal view.

| Instrument | What it tells the player |
| --- | --- |
| Condition, Loss, Care active | Current player condition, ongoing loss per second and whether care has been used. |
| Restrictions | Which of the player's arms and legs are impaired. |
| Weapon | Equipped item. For guns, remaining rounds, capacity, ammunition type and current firing rate. |
| Walker list | Each subject's number, type, activity, current and maximum condition, and any knockout countdown or recorded projectile exits. |
| Selection arrow | Identifies the subject described by the detailed readings. Contact with a subject selects it. |
| Fractures, Bodies, Separations, Feet | Fracture restrictions, remaining body sections, separations and the number of feet providing support. |
| Failed muscles | Number of failed functions out of twelve and the failure threshold. |
| Muscle, Slice, Peak, ON / OFF | Last affected muscle, damage at the contacted section, worst damage anywhere along it and whether it still functions. |
| Flex and Curl | Available movement commands and the amount of finger closure on each side. |
| Hits and Fragments | Recorded damaging contacts and loose fragments belonging to the selected subject. |
| Frame, Flex and Impulse | Remaining structural support, visible deformation in millimetres and the force of the latest impact in game units. |
| Organ readings and Stamina | Heart, individual lung, brain, liver and endurance readings. |
| Internal travel and Compression | How far internal structures have moved and how much they are compressed. |
| Fluid | Moving and settled blood in the room. |
| Display | Current resolution and whether VSync is on. |

With instruments visible, hold **Space** to flex the subjects' elbows and knees or **G** to curl their fingers. These actions apply to the group, not just the subject marked by the arrow. An impaired muscle may not respond. Releasing the key ends the request; it does not repair damage.

## Resets and persistence

| Action | What changes | What stays |
| --- | --- | --- |
| Pause and resume | The encounter stops and continues. | Position, injuries, walker group, weapon state and shop choices. |
| Change type or count | The pending group selection changes. | Everyone currently in the room. |
| Replace walkers with Z or Spawn | A fresh group replaces the current group. | Player position, condition, care use, held item, ammunition counts, shop choices and existing room stains. |
| Reset gun in the shop | Only the selected gun returns to level 0 and Normal ammunition. | Its remaining round count and all other guns' settings. |
| F5, Restart room or player depletion | A fresh encounter restores player condition, limbs, care and full loads. It clears damage and marks, equips the 9 mm and restores the area's starting group. | All firearm upgrades and ammunition choices. |
| Select another area | The previous encounter ends. The chosen area starts fresh with instruments hidden. | All firearm upgrades and ammunition choices. |
| Quit and start again | A new session begins with default weapon settings and Normal ammunition. | No encounter progress, saved builds or permanent unlocks carry over. |

**Use Z for fresh opponents, F5 for a fresh encounter, and Reset gun for a fresh weapon configuration.** These are separate actions.
