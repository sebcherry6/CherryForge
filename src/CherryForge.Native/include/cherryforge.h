/*
 * CherryForge's fight, as a C API (CherryForgeNative.dll, built from src/CherryForge.Native).
 *
 * The DLL runs the whole fight - movement, moves, hits, ki, rounds - exactly like the MonoGame game, and
 * Unreal just draws what it says. Typical frame:
 *
 *     cf_tick(fight, p1Buttons, p2Buttons);      once per 1/60th of a second
 *     cf_match(fight, &match);                   round, clock, camera, super pauses...
 *     cf_fighter(fight, 1, &p1);                 where P1 is and what they're doing
 *     cf_fighter(fight, 2, &p2);
 *     n = cf_events(fight, events, 32);          hits, swings, KOs - for sounds and effects
 *
 * A fighter's animations come back as numbers; cf_animation_name turns one into its fighter.json name
 * ("stand", "jab"), which is what Unreal looks its own animations up by. Names never change mid-fight.
 *
 * Positions are stage units: the classic 320-wide fight space, x = 0 the middle, y = 0 the floor, and up
 * is NEGATIVE y. Nothing here throws; a function that fails returns 0 and cf_last_error says why.
 * Not thread-safe across fights' ticks - call it all from the game thread.
 *
 * If a struct or a function changes, CF_API_VERSION goes up - check cf_api_version() matches on load.
 */
#pragma once

#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

#define CF_API_VERSION 2

/* ---- buttons: OR these together for cf_tick ------------------------------------------------------ */
#define CF_BUTTON_UP     (1 << 0)
#define CF_BUTTON_DOWN   (1 << 1)
#define CF_BUTTON_LEFT   (1 << 2)
#define CF_BUTTON_RIGHT  (1 << 3)
#define CF_BUTTON_A      (1 << 4)   /* light kick   (J) */
#define CF_BUTTON_B      (1 << 5)   /* medium kick  (K) */
#define CF_BUTTON_C      (1 << 6)   /* heavy kick   (L) */
#define CF_BUTTON_X      (1 << 7)   /* light punch  (U) */
#define CF_BUTTON_Y      (1 << 8)   /* medium punch (I) */
#define CF_BUTTON_Z      (1 << 9)   /* heavy punch  (O) */
#define CF_BUTTON_START  (1 << 10)
#define CF_BUTTON_FORGE  (1 << 11)  /* ki / Forge button */

/* ---- what a fighter is doing (CfFighterView.state) -------------------------------------------------- */
enum CfState {
    CF_STATE_INTRO, CF_STATE_STAND, CF_STATE_WALK, CF_STATE_CROUCH, CF_STATE_JUMP_START, CF_STATE_AIR,
    CF_STATE_LAND, CF_STATE_RUN, CF_STATE_GUARD, CF_STATE_ATTACK, CF_STATE_GUARD_HIT, CF_STATE_HIT_STUN,
    CF_STATE_FALL, CF_STATE_DOWN, CF_STATE_GET_UP, CF_STATE_WIN, CF_STATE_LOSE, CF_STATE_DAZED,
    CF_STATE_THROWN, CF_STATE_CHARGE, CF_STATE_CINEMATIC
};

/* ---- where the match is (CfMatchView.phase) --------------------------------------------------------- */
enum CfPhase {
    CF_PHASE_INTRO, CF_PHASE_ROUND_CALL, CF_PHASE_FIGHT_CALL, CF_PHASE_FIGHTING, CF_PHASE_ROUND_OVER,
    CF_PHASE_MATCH_OVER, CF_PHASE_MELTDOWN
};

/* ---- things that happened this tick (CfEvent.kind) ------------------------------------------------- */
enum CfEventKind {
    CF_EVENT_SWING, CF_EVENT_HIT, CF_EVENT_HEAVY_HIT, CF_EVENT_GUARD, CF_EVENT_KNOCK_OUT, CF_EVENT_FLOOR_IMPACT,
    CF_EVENT_ROUND_CALL, CF_EVENT_FIGHT, CF_EVENT_COUNTER, CF_EVENT_SUPER_PAUSE, CF_EVENT_STRIKE_WHILE_HOT,
    CF_EVENT_MELTDOWN_FINISH, CF_EVENT_WALL_BOUNCE, CF_EVENT_OVERHEAT, CF_EVENT_GRAB, CF_EVENT_THROW_ESCAPE,
    CF_EVENT_PROJECTILE_FIRED, CF_EVENT_PROJECTILE_CLASH, CF_EVENT_ARMOUR, CF_EVENT_CINEMATIC_START,
    CF_EVENT_CINEMATIC_IMPACT, CF_EVENT_KI_CHARGE
};

/* ---- CfFighterView.flags ----------------------------------------------------------------------------- */
#define CF_FIGHTER_AIRBORNE      (1 << 0)
#define CF_FIGHTER_KNOCKED_OUT   (1 << 1)
#define CF_FIGHTER_CONTROL       (1 << 2)
#define CF_FIGHTER_SIMPLE_INPUTS (1 << 3)
#define CF_FIGHTER_CHARGING      (1 << 4)
#define CF_FIGHTER_STARTED_MOVE  (1 << 5)

typedef struct CfOptions {
    const char* p1;          /* fighter ids, UTF-8 (the folder names in content/fighters) */
    const char* p2;
    const char* arena;       /* arena id (folder in content/arenas), "" for a plain one */
    int32_t p1Cpu, p2Cpu;    /* -1 = a person, 0/1/2 = CPU easy/normal/hard */
    int32_t p1Simple, p2Simple;
    int32_t skipIntros;
} CfOptions;

typedef struct CfFighterView {
    float x, y;
    float velX, velY;        /* velX is relative to facing: positive = forwards */
    int32_t facing;          /* 1 = right, -1 = left */
    int32_t state;           /* CfState */
    int32_t stateTime;
    int32_t move;            /* the move's state number, -1 for none */
    int32_t anim;            /* animation number, -1 for none */
    int32_t animFrame;
    int32_t animTime;        /* ticks since the animation started - sample the Unreal animation here */
    int32_t animLength;      /* total ticks, -1 if it holds on a frame forever */
    int32_t life, maxLife;
    int32_t ki, maxKi;
    int32_t power, maxPower;
    int32_t hitPause;        /* frozen this many ticks (hit stop) */
    int32_t flags;           /* CF_FIGHTER_* */
    float scale;
} CfFighterView;

typedef struct CfMatchView {
    int32_t frame;
    int32_t phase;           /* CfPhase */
    int32_t phaseTime;
    int32_t round;
    int32_t p1Wins, p2Wins;
    int32_t timeLeft;        /* round clock, seconds */
    float cameraX, cameraY;  /* where the fight's camera is centred */
    int32_t superPauseTime;  /* frozen for a super while above 0 */
    int32_t superPauseOwner; /* 1 or 2, 0 for none */
    int32_t matchWinner;     /* 1 or 2 once it's over */
    int32_t meltdownTimeLeft;
    int32_t projectileCount;
} CfMatchView;

typedef struct CfProjectileView {
    int32_t owner;
    float x, y;
    float startX, startY;    /* a beam stretches back to here */
    int32_t facing;
    int32_t beam;            /* 1 = beam, 0 = blast */
    int32_t anim, animFrame;
    int32_t age, timeLeft;
} CfProjectileView;

typedef struct CfEvent {
    int32_t kind;            /* CfEventKind */
    float x, y;
} CfEvent;

int32_t  cf_api_version(void);
int32_t  cf_open_content(const char* contentRoot);
int32_t  cf_create(const CfOptions* options);
void     cf_destroy(int32_t fight);
int32_t  cf_tick(int32_t fight, uint16_t p1Buttons, uint16_t p2Buttons);
int32_t  cf_match(int32_t fight, CfMatchView* view);
int32_t  cf_fighter(int32_t fight, int32_t player, CfFighterView* view);
int32_t  cf_projectiles(int32_t fight, CfProjectileView* views, int32_t most);
int32_t  cf_events(int32_t fight, CfEvent* events, int32_t most);
uint32_t cf_checksum(int32_t fight);
int32_t  cf_save(int32_t fight);
int32_t  cf_restore(int32_t fight, int32_t slot, int32_t frame);
void     cf_forget(int32_t fight, int32_t slot);
int32_t  cf_animation_name(int32_t fight, int32_t player, int32_t anim, char* buffer, int32_t size);
int32_t  cf_last_error(char* buffer, int32_t size);

#ifdef __cplusplus
}
#endif
