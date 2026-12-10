// SPDX-License-Identifier: GPL-3.0-or-later
// Included at the end of upstream ui.cpp so commands use the same callbacks as the in-game menu.
namespace ui {
namespace {
struct TrainerEntry { const char *id, *kind, *page, *row; };
const TrainerEntry trainerEntries[] = {
#include "trainer_rows.inc"
};
Ped gravityOwner{};
double gravityUntil = 0;

void restoreGravity() {
    if (game::exists(gravityOwner)) PED::SET_PED_GRAVITY(gravityOwner, TRUE);
    gravityOwner = {};
}
const char* movementTool(const std::string& id) {
    Ped ped = game::me();
    if (!game::exists(ped)) return "no-player";
    if (id == "clean") {
        PED::CLEAR_PED_BLOOD_DAMAGE(ped);
        PED::CLEAR_PED_WETNESS(ped);
    } else if (id == "wash") {
        Vehicle vehicle = game::vehicle();
        if (!game::exists(vehicle)) return "no-vehicle";
        VEHICLE::SET_VEHICLE_DIRT_LEVEL(vehicle, 0.f);
    } else if (id == "up" || id == "forward") {
        teleport::Request request;
        request.to = game::offset(game::mover(), 0.f, id == "forward" ? 5.f : 0.f, id == "up" ? 5.f : 0.f);
        request.mode = teleport::Mode::Exact;
        request.label = "LARP Trainer";
        if (!teleport::land(request).ok) return "no-landing";
    } else {
        if (!PED::IS_PED_ON_FOOT(ped)) return "on-foot-only";
        if (id == "antigravity") {
            if (gravityOwner.valid()) { restoreGravity(); return "off"; }
            gravityOwner = ped;
            gravityUntil = util::now() + 3.0;
            PED::SET_PED_GRAVITY(ped, FALSE);
            return "temporary";
        }
        Vector3 velocity = vh::invoke<Vector3>(0x95BE623A0D24F67Eull, ped, FALSE)  /* world-space speed vector */;
        if (id == "jump") {
            if (ENTITY::IS_ENTITY_IN_AIR(ped)) return "on-ground-only";
            velocity.z = 14.f;
        } else if (id == "dash") {
            if (!ENTITY::IS_ENTITY_IN_AIR(ped)) return "in-air-only";
            Vector3 forward = ENTITY::GET_ENTITY_FORWARD_VECTOR(ped);
            velocity.x = forward.x * 15.f;
            velocity.y = forward.y * 15.f;
        } else return "unknown";
        ENTITY::SET_ENTITY_VELOCITY(ped, velocity);
    }
    return "dispatched";
}

const char* runTrainerEntry(const TrainerEntry& entry) {
    const std::string kind(entry.kind);
    if (kind == "custom") return movementTool(entry.id);
    for (int id = 0; id < int(g_menus.size()); ++id) {
        if (g_menus[id].title != entry.page) continue;
        if (kind == "page" || kind == "focus") {
            g_nav.clear();
            open();
            push(id);
            if (kind == "page") return "opened";
        }
        auto& menu = get(id);
        if (kind != "focus") runRebuild(id);
        for (size_t pos = 0; pos < menu.items.size(); ++pos) {
            auto& item = menu.items[pos];
            if (item.label != i18n::tr(entry.row)) continue;
            if (!gateExperimental(item)) return "unavailable";
            if (kind == "focus") {
                g_nav.back().sel = int(pos);
                clampScroll(g_nav.back(), int(menu.items.size()));
                return "opened";
            }
            if (std::string(entry.page) == "Vehicle Options" && !game::exists(game::vehicle()) &&
                !(kind == "toggle" && item.b && *item.b)) return "no-vehicle";
            if (kind == "action" && item.type == Type::Action && item.fn) {
                activate(item); return "dispatched";
            }
            if (kind == "toggle" && item.type == Type::Toggle && item.b) {
                bool* state = item.b;
                activate(item); return *state ? "on" : "off";
            }
            return "unavailable";
        }
        return "unavailable";
    }
    return "unavailable";
}
}  // namespace
void trainerTick(double now) {
    if (gravityOwner.valid() && (now >= gravityUntil || !(gravityOwner == game::me()))) restoreGravity();
}
void trainerRequest(const std::string& id) {
    for (const auto& entry : trainerEntries) {
        if (id != entry.id) continue;
        const char* result = runTrainerEntry(entry);
        util::log("lab: trainer %s %s", entry.id, result);
        return;
    }
    util::log("lab: trainer unknown unavailable");
}
}  // namespace ui
