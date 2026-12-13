from dataclasses import dataclass

COLS, ROWS = 11, 12

COMMANDER = "commander"
INFANTRY = "infantry"
TANK = "tank"
MILITIA = "militia"
ENGINEER = "engineer"
ARTILLERY = "artillery"
ANTI_AIR = "anti_air"
ROCKET = "rocket"
AIR_FORCE = "air_force"
WARSHIP = "warship"
HEADQUARTER = "headquarter"

SCORES = {
    COMMANDER: 100,
    INFANTRY: 10,
    MILITIA: 10,
    ENGINEER: 10,
    ANTI_AIR: 10,
    HEADQUARTER: 10,
    TANK: 20,
    ROCKET: 20,
    ARTILLERY: 30,
    AIR_FORCE: 40,
    WARSHIP: 80,
}

# (mã quân, loại, x, y) của phe đỏ; phe xanh đối xứng qua giữa bàn (y -> 11 - y)
RED_LAYOUT = [
    ("cmd", COMMANDER, 6, 0),
    ("ship1", WARSHIP, 1, 1),
    ("air1", AIR_FORCE, 4, 1),
    ("hq1", HEADQUARTER, 5, 1),
    ("hq2", HEADQUARTER, 7, 1),
    ("air2", AIR_FORCE, 8, 1),
    ("art1", ARTILLERY, 3, 2),
    ("rkt", ROCKET, 6, 2),
    ("art2", ARTILLERY, 9, 2),
    ("ship2", WARSHIP, 2, 3),
    ("aa1", ANTI_AIR, 4, 3),
    ("tank1", TANK, 5, 3),
    ("tank2", TANK, 7, 3),
    ("aa2", ANTI_AIR, 8, 3),
    ("inf1", INFANTRY, 2, 4),
    ("eng1", ENGINEER, 3, 4),
    ("mil", MILITIA, 6, 4),
    ("eng2", ENGINEER, 9, 4),
    ("inf2", INFANTRY, 10, 4),
]

DIRS4 = [(0, 1), (0, -1), (-1, 0), (1, 0)]
DIRS8 = DIRS4 + [(-1, 1), (1, 1), (-1, -1), (1, -1)]


@dataclass
class Piece:
    piece_id: str
    kind: str
    side: str
    x: int
    y: int
    alive: bool = True
    hero: bool = False
    score: int = 0


def initial_pieces():
    pieces = []
    for code, kind, x, y in RED_LAYOUT:
        pieces.append(Piece("r_" + code, kind, "red", x, y, score=SCORES[kind]))
        pieces.append(Piece("b_" + code, kind, "blue", x, ROWS - 1 - y, score=SCORES[kind]))
    return pieces


def other_side(side):
    return "blue" if side == "red" else "red"


def in_bounds(x, y):
    return 0 <= x < COLS and 0 <= y < ROWS


def is_sea(x):
    return x < 2


def is_headquarter(x, y):
    return (x, y) in {(5, 1), (7, 1), (5, 10), (7, 10)}


def is_shallow_ford(x):
    return x in (5, 7)


def is_deep_river(x, y):
    return x > 2 and y in (5, 6) and x not in (5, 7)


def is_crossing_river(from_y, to_y):
    return (from_y <= 5 and to_y >= 6) or (from_y >= 6 and to_y <= 5)


def is_warship_water_step(x1, y1, x2, y2):
    end1_water = (x1 <= 2) or is_deep_river(x1, y1)
    end2_water = (x2 <= 2) or is_deep_river(x2, y2)
    if not end1_water or not end2_water:
        return False

    if x1 != x2 and y1 != y2:
        min_x = min(x1, x2)
        min_y = min(y1, y2)
        return min_x < 2 or min_y == 5

    return True


def has_land_on_path(from_x, from_y, to_x, to_y):
    dx = (1 if to_x > from_x else (-1 if to_x < from_x else 0))
    dy = (1 if to_y > from_y else (-1 if to_y < from_y else 0))
    steps = max(abs(to_x - from_x), abs(to_y - from_y))
    for step in range(1, steps + 1):
        prev_x = from_x + dx * (step - 1)
        prev_y = from_y + dy * (step - 1)
        cx = from_x + dx * step
        cy = from_y + dy * step
        if not is_warship_water_step(prev_x, prev_y, cx, cy):
            return True
    return False


def is_carrier(kind):
    return kind in (TANK, AIR_FORCE, WARSHIP, ENGINEER)


def can_carry(carrier, passenger):
    if carrier == HEADQUARTER:
        return passenger == COMMANDER
    if carrier == ENGINEER:
        return passenger in (ARTILLERY, ANTI_AIR, ROCKET)
    if carrier == TANK:
        return passenger in (COMMANDER, INFANTRY, MILITIA)
    if carrier == AIR_FORCE:
        return passenger in (COMMANDER, INFANTRY, MILITIA, TANK)
    if carrier == WARSHIP:
        return passenger in (COMMANDER, INFANTRY, MILITIA, TANK, AIR_FORCE)
    return False


def can_stack(moving, occupants):
    if not occupants:
        return False
    if any(p.side != moving.side for p in occupants):
        return False

    if any(p.kind == HEADQUARTER for p in occupants):
        return len(occupants) == 1 and moving.kind == COMMANDER

    involves_engineer = moving.kind == ENGINEER or any(p.kind == ENGINEER for p in occupants)
    if involves_engineer:
        if len(occupants) != 1:
            return False
        dest_piece = occupants[0]
        at_river_bank = dest_piece.y in (5, 6) and not is_sea(dest_piece.x)
        if not at_river_bank:
            return False
        if dest_piece.kind == ENGINEER:
            return can_carry(ENGINEER, moving.kind)
        if moving.kind == ENGINEER:
            return can_carry(ENGINEER, dest_piece.kind)
        return False

    combined = list(occupants) + [moving]

    if any(p.kind == WARSHIP for p in combined):
        if sum(1 for p in combined if p.kind == WARSHIP) != 1:
            return False
        passengers = [p for p in combined if p.kind != WARSHIP]
        if len(passengers) > 2 or not all(can_carry(WARSHIP, p.kind) for p in passengers):
            return False
        if len(passengers) == 2:
            return sum(1 for p in passengers if p.kind == AIR_FORCE) == 1
        return True

    if any(p.kind == AIR_FORCE for p in combined):
        if sum(1 for p in combined if p.kind == AIR_FORCE) != 1:
            return False
        passengers = [p for p in combined if p.kind != AIR_FORCE]
        if len(passengers) > 2 or not all(can_carry(AIR_FORCE, p.kind) for p in passengers):
            return False
        if len(passengers) == 2:
            return sum(1 for p in passengers if p.kind == TANK) == 1
        return True

    if any(p.kind == TANK for p in combined):
        if sum(1 for p in combined if p.kind == TANK) != 1:
            return False
        passengers = [p for p in combined if p.kind != TANK]
        return len(passengers) == 1 and can_carry(TANK, passengers[0].kind)

    return False


def has_multiple_capture_modes(kind):
    return kind == WARSHIP


def get_fire_ring_radius(kind):
    if kind == ANTI_AIR:
        return 1
    if kind == ROCKET:
        return 2
    if kind == WARSHIP:
        return 1
    return 0


def is_within_fire_ring(defender, x, y):
    r = get_fire_ring_radius(defender.kind)
    if r <= 0:
        return False
    return abs(defender.x - x) + abs(defender.y - y) <= r


def pieces_at(pieces, x, y):
    return [p for p in pieces if p.alive and p.x == x and p.y == y]


def has_enemy(piece, occupants):
    return any(p.side != piece.side for p in occupants)


def find_piece(pieces, piece_id):
    return next((p for p in pieces if p.piece_id == piece_id and p.alive), None)


def get_enemy_anti_air_defenders_at(pieces, friendly_side, x, y):
    return [
        p for p in pieces
        if p.alive and p.side != friendly_side
        and p.kind in (ANTI_AIR, ROCKET, WARSHIP)
        and is_within_fire_ring(p, x, y)
    ]


def get_distinct_fire_ring_defenders_on_flight(pieces, air_piece, from_x, from_y, to_x, to_y):
    result = []
    dx = 1 if to_x > from_x else (-1 if to_x < from_x else 0)
    dy = 1 if to_y > from_y else (-1 if to_y < from_y else 0)
    steps = max(abs(to_x - from_x), abs(to_y - from_y))
    for step in range(1, steps + 1):
        cx = from_x + dx * step
        cy = from_y + dy * step
        for d in get_enemy_anti_air_defenders_at(pieces, air_piece.side, cx, cy):
            if d not in result:
                result.append(d)
    return result


def find_first_fire_ring_intersection_on_flight(pieces, air_piece, from_x, from_y, to_x, to_y):
    dx = 1 if to_x > from_x else (-1 if to_x < from_x else 0)
    dy = 1 if to_y > from_y else (-1 if to_y < from_y else 0)
    steps = max(abs(to_x - from_x), abs(to_y - from_y))
    for step in range(1, steps + 1):
        cx = from_x + dx * step
        cy = from_y + dy * step
        defenders = get_enemy_anti_air_defenders_at(pieces, air_piece.side, cx, cy)
        if defenders:
            return (cx, cy), defenders
    return None, []


def can_air_force_reach_target(pieces, air_piece, from_x, from_y, to_x, to_y):
    edge_cell, edge_defenders = find_first_fire_ring_intersection_on_flight(
        pieces, air_piece, from_x, from_y, to_x, to_y
    )
    defenders_at_target = get_enemy_anti_air_defenders_at(pieces, air_piece.side, to_x, to_y)

    if air_piece.hero:
        return True, edge_cell, edge_defenders, defenders_at_target

    defenders_on_path = get_distinct_fire_ring_defenders_on_flight(
        pieces, air_piece, from_x, from_y, to_x, to_y
    )
    if not defenders_on_path:
        return True, edge_cell, edge_defenders, defenders_at_target
    if len(defenders_on_path) >= 2:
        return False, edge_cell, edge_defenders, defenders_at_target

    return defenders_on_path[0] in defenders_at_target, edge_cell, edge_defenders, defenders_at_target


def can_heavy_cross_river(piece, to_x, to_y, is_capture_move):
    if not is_crossing_river(piece.y, to_y):
        return True
    if piece.x == to_x and is_shallow_ford(piece.x):
        return True
    return is_capture_move


def add_step_moves(pieces, piece, moves, max_steps, diagonal, allow_deep_river=True):
    for dx, dy in (DIRS8 if diagonal else DIRS4):
        for step in range(1, max_steps + 1):
            tx, ty = piece.x + dx * step, piece.y + dy * step
            if not in_bounds(tx, ty) or is_sea(tx):
                break
            occs = pieces_at(pieces, tx, ty)
            if not occs:
                if not allow_deep_river and not can_heavy_cross_river(piece, tx, ty, is_capture_move=False):
                    break
                if not is_headquarter(tx, ty):
                    moves.add((tx, ty))
            else:
                if has_enemy(piece, occs):
                    if allow_deep_river or can_heavy_cross_river(piece, tx, ty, is_capture_move=True):
                        moves.add((tx, ty))
                elif can_stack(piece, occs):
                    if allow_deep_river or can_heavy_cross_river(piece, tx, ty, is_capture_move=False):
                        moves.add((tx, ty))
                break


def add_shore_shot(pieces, piece, moves, allow_diagonal=False):
    if piece.x != 2:
        return
    if allow_diagonal:
        for dy in (-1, 0, 1):
            ty = piece.y + dy
            if in_bounds(1, ty) and has_enemy(piece, pieces_at(pieces, 1, ty)):
                moves.add((1, ty))
    else:
        if has_enemy(piece, pieces_at(pieces, 1, piece.y)):
            moves.add((1, piece.y))


def commander_moves(pieces, piece, moves, bonus):
    dirs = DIRS8 if piece.hero else DIRS4
    for idx, (dx, dy) in enumerate(dirs):
        for step in range(1, max(COLS, ROWS)):
            tx, ty = piece.x + dx * step, piece.y + dy * step
            if not in_bounds(tx, ty) or is_sea(tx):
                break
            occs = pieces_at(pieces, tx, ty)
            if not occs:
                moves.add((tx, ty))
            else:
                enemy = next((p for p in occs if p.side != piece.side), None)
                if enemy is not None:
                    is_exposed_enemy_cmd = (
                        idx < 4
                        and enemy.kind == COMMANDER
                        and not any(p.side == enemy.side and is_carrier(p.kind) for p in occs)
                    )
                    if step <= 1 + bonus or is_exposed_enemy_cmd:
                        moves.add((tx, ty))
                elif can_stack(piece, occs):
                    moves.add((tx, ty))
                break


def anti_air_moves(pieces, piece, moves, bonus):
    add_step_moves(pieces, piece, moves, 1 + bonus, diagonal=piece.hero, allow_deep_river=False)
    if piece.x == 2:
        max_sea_range = 1 + bonus
        dirs = DIRS8 if piece.hero else DIRS4
        for dx, dy in dirs:
            for step in range(1, max_sea_range + 1):
                tx, ty = piece.x + dx * step, piece.y + dy * step
                if not in_bounds(tx, ty) or not is_sea(tx):
                    break
                occs = pieces_at(pieces, tx, ty)
                if occs:
                    if has_enemy(piece, occs):
                        moves.add((tx, ty))
                    break


def tank_moves(pieces, piece, moves, bonus):
    max_range = 2 + bonus
    dirs = DIRS8 if piece.hero else DIRS4
    for dx, dy in dirs:
        for step in range(1, max_range + 1):
            tx, ty = piece.x + dx * step, piece.y + dy * step
            if not in_bounds(tx, ty):
                break
            if is_sea(tx):
                if has_enemy(piece, pieces_at(pieces, tx, ty)):
                    moves.add((tx, ty))
                break
            occs = pieces_at(pieces, tx, ty)
            if not occs:
                if not is_headquarter(tx, ty):
                    moves.add((tx, ty))
            else:
                if has_enemy(piece, occs) or can_stack(piece, occs):
                    moves.add((tx, ty))
                break


def artillery_moves(pieces, piece, moves, bonus):
    max_range = 3 + bonus
    for dx, dy in DIRS8:
        screened = False
        for step in range(1, max_range + 1):
            tx, ty = piece.x + dx * step, piece.y + dy * step
            if not in_bounds(tx, ty):
                break
            occs = pieces_at(pieces, tx, ty)
            if not screened:
                if not occs:
                    if (
                        not is_sea(tx)
                        and not is_headquarter(tx, ty)
                        and can_heavy_cross_river(piece, tx, ty, is_capture_move=False)
                    ):
                        moves.add((tx, ty))
                else:
                    if has_enemy(piece, occs):
                        moves.add((tx, ty))
                    elif can_stack(piece, occs) and can_heavy_cross_river(piece, tx, ty, is_capture_move=False):
                        moves.add((tx, ty))
                    screened = True
            else:
                if occs:
                    if has_enemy(piece, occs):
                        moves.add((tx, ty))
                    break


def rocket_moves(pieces, piece, moves, bonus):
    for i, (dx, dy) in enumerate(DIRS8):
        max_r = (1 if i >= 4 else 2) + bonus
        for step in range(1, max_r + 1):
            tx, ty = piece.x + dx * step, piece.y + dy * step
            if not in_bounds(tx, ty):
                break
            occs = pieces_at(pieces, tx, ty)
            if not occs:
                if (
                    not is_sea(tx)
                    and not is_headquarter(tx, ty)
                    and can_heavy_cross_river(piece, tx, ty, is_capture_move=False)
                ):
                    moves.add((tx, ty))
            else:
                if has_enemy(piece, occs):
                    moves.add((tx, ty))
                elif can_stack(piece, occs) and can_heavy_cross_river(piece, tx, ty, is_capture_move=False):
                    moves.add((tx, ty))
                break


def air_force_moves(pieces, piece, moves, bonus):
    for dx, dy in DIRS8:
        for step in range(1, 4 + bonus + 1):
            tx, ty = piece.x + dx * step, piece.y + dy * step
            if not in_bounds(tx, ty):
                break
            occs = pieces_at(pieces, tx, ty)
            if not occs:
                if not is_headquarter(tx, ty) and not is_sea(tx):
                    moves.add((tx, ty))
            elif has_enemy(piece, occs) or can_stack(piece, occs):
                moves.add((tx, ty))


def warship_moves(pieces, piece, moves, bonus):
    max_range = 4 + bonus
    for dx, dy in DIRS8:
        hit_land = False
        for step in range(1, max_range + 1):
            prev_x = piece.x + dx * (step - 1)
            prev_y = piece.y + dy * (step - 1)
            tx = piece.x + dx * step
            ty = piece.y + dy * step
            if not in_bounds(tx, ty):
                break
            if not is_warship_water_step(prev_x, prev_y, tx, ty):
                hit_land = True
            occs = pieces_at(pieces, tx, ty)
            if not hit_land:
                if not occs or has_enemy(piece, occs) or can_stack(piece, occs):
                    moves.add((tx, ty))
            else:
                if step > 3:
                    break
                enemy = next((p for p in occs if p.side != piece.side), None)
                if enemy is not None and enemy.kind != WARSHIP:
                    moves.add((tx, ty))


def valid_moves(pieces, piece):
    moves = set()
    if not piece.alive:
        return moves
    if is_sea(piece.x) and piece.kind not in (WARSHIP, AIR_FORCE):
        return moves

    bonus = 1 if piece.hero else 0

    if piece.kind == HEADQUARTER:
        if piece.hero:
            add_step_moves(pieces, piece, moves, 2, diagonal=True, allow_deep_river=True)
    elif piece.kind == COMMANDER:
        commander_moves(pieces, piece, moves, bonus)
    elif piece.kind == INFANTRY:
        add_step_moves(pieces, piece, moves, 1 + bonus, diagonal=piece.hero, allow_deep_river=True)
        add_shore_shot(pieces, piece, moves, allow_diagonal=False)
    elif piece.kind == MILITIA:
        add_step_moves(pieces, piece, moves, 1 + bonus, diagonal=True, allow_deep_river=True)
        add_shore_shot(pieces, piece, moves, allow_diagonal=True)
    elif piece.kind == ENGINEER:
        add_step_moves(pieces, piece, moves, 1 + bonus, diagonal=piece.hero, allow_deep_river=True)
        add_shore_shot(pieces, piece, moves, allow_diagonal=False)
    elif piece.kind == ANTI_AIR:
        anti_air_moves(pieces, piece, moves, bonus)
    elif piece.kind == TANK:
        tank_moves(pieces, piece, moves, bonus)
    elif piece.kind == ARTILLERY:
        artillery_moves(pieces, piece, moves, bonus)
    elif piece.kind == ROCKET:
        rocket_moves(pieces, piece, moves, bonus)
    elif piece.kind == AIR_FORCE:
        air_force_moves(pieces, piece, moves, bonus)
    elif piece.kind == WARSHIP:
        warship_moves(pieces, piece, moves, bonus)

    if piece.kind in (ANTI_AIR, ROCKET, WARSHIP):
        for p in pieces:
            if (
                p.alive
                and p.side != piece.side
                and p.kind == AIR_FORCE
                and not p.hero
                and is_within_fire_ring(piece, p.x, p.y)
            ):
                moves.add((p.x, p.y))

    return moves


def can_piece_threaten_square(pieces, attacker, target_x, target_y):
    if not attacker.alive or (attacker.kind == HEADQUARTER and not attacker.hero):
        return False
    if (target_x, target_y) not in valid_moves(pieces, attacker):
        return False
    if attacker.kind == AIR_FORCE and not attacker.hero:
        can_reach, _, _, _ = can_air_force_reach_target(
            pieces, attacker, attacker.x, attacker.y, target_x, target_y
        )
        return can_reach
    return True


def can_commander_project_cross(pieces, cmd):
    if not cmd.alive:
        return False
    on_warship_at_open_sea = is_sea(cmd.x) and any(
        p.alive and p.side == cmd.side and p.x == cmd.x and p.y == cmd.y and p.kind == WARSHIP
        for p in pieces
    )
    return not on_warship_at_open_sea


def get_commander_cross_cells(pieces, cmd, ignore_piece=None):
    cells = set()
    if not can_commander_project_cross(pieces, cmd):
        return cells
    for dx, dy in DIRS4:
        for step in range(1, max(COLS, ROWS)):
            tx, ty = cmd.x + dx * step, cmd.y + dy * step
            if not in_bounds(tx, ty) or is_sea(tx):
                break
            occs = [p for p in pieces_at(pieces, tx, ty) if p is not ignore_piece]
            if not occs:
                cells.add((tx, ty))
            else:
                if tx == 2 and all(p.kind == WARSHIP for p in occs):
                    cells.add((tx, ty))
                    continue
                break
    return cells


def find_commander_cross_intersection(pieces, moving_cmd, from_x, from_y, to_x, to_y):
    enemy_side = other_side(moving_cmd.side)
    enemy_cmd = next(
        (p for p in pieces if p.alive and p.side == enemy_side and p.kind == COMMANDER),
        None,
    )
    if enemy_cmd is None:
        return None, None
    if to_x == enemy_cmd.x and to_y == enemy_cmd.y:
        return None, None
    if not can_commander_project_cross(pieces, enemy_cmd):
        return None, None

    cross_cells = get_commander_cross_cells(pieces, enemy_cmd, ignore_piece=moving_cmd)
    dx = 1 if to_x > from_x else (-1 if to_x < from_x else 0)
    dy = 1 if to_y > from_y else (-1 if to_y < from_y else 0)
    steps = max(abs(to_x - from_x), abs(to_y - from_y))

    for step in range(1, steps + 1):
        cx = from_x + dx * step
        cy = from_y + dy * step
        if cx == to_x and cy == to_y:
            protected = any(
                p.alive
                and p.side == moving_cmd.side
                and p is not moving_cmd
                and p.x == cx
                and p.y == cy
                and (is_carrier(p.kind) or p.kind == HEADQUARTER)
                for p in pieces
            )
            if protected:
                continue
        if (cx, cy) in cross_cells:
            return (cx, cy), enemy_cmd

    return None, None


def collect_pending_hero_promotions(pieces, moved_side):
    promoted = []
    enemy_side = other_side(moved_side)
    enemy_cmd = next(
        (p for p in pieces if p.alive and p.side == enemy_side and p.kind == COMMANDER),
        None,
    )
    if enemy_cmd is not None:
        for p in pieces:
            if not p.alive or p.hero or p.side != moved_side:
                continue
            if p.kind in (COMMANDER, HEADQUARTER):
                continue
            if can_piece_threaten_square(pieces, p, enemy_cmd.x, enemy_cmd.y):
                if p not in promoted:
                    promoted.append(p)

    for s in ("red", "blue"):
        cmd = next((p for p in pieces if p.alive and p.side == s and p.kind == COMMANDER), None)
        if cmd is None:
            continue
        defenders = [p for p in pieces if p.alive and p.side == s and p.kind != COMMANDER]
        if len(defenders) == 1 and not defenders[0].hero:
            if defenders[0] not in promoted:
                promoted.append(defenders[0])

    return promoted


def apply_hero_promotions(to_promote):
    promoted_ids = []
    for p in to_promote:
        if p.alive and not p.hero:
            p.hero = True
            p.score += 10
            promoted_ids.append(p.piece_id)
    return promoted_ids


def kill_enemies(attacker, enemies, promoted_ids):
    for e in enemies:
        e.alive = False
        if e.kind == COMMANDER and not attacker.hero:
            attacker.hero = True
            attacker.score += 10
            if attacker.piece_id not in promoted_ids:
                promoted_ids.append(attacker.piece_id)


def get_deployment_remaining_ids(pieces, moved_piece, from_x, from_y, to_x, to_y, other_stack):
    if any(p.kind == COMMANDER and not p.alive for p in pieces):
        return []

    remaining = [
        p for p in other_stack
        if p.alive
        and p.x == from_x
        and p.y == from_y
        and (p.kind != HEADQUARTER or p.hero)
        and (not is_sea(from_x) or p.kind == WARSHIP)
    ]

    if (
        not remaining
        and moved_piece.kind == WARSHIP
        and is_sea(from_x)
        and (to_x == 2 or is_deep_river(to_x, to_y))
    ):
        remaining = [
            p for p in other_stack
            if p.alive
            and p.x == to_x
            and p.y == to_y
            and (p.kind != HEADQUARTER or p.hero)
        ]

    return [p.piece_id for p in remaining]


def _resolve_carried(pieces, piece, from_x, from_y, move_stack, carried_ids):
    stackable = [
        p for p in pieces_at(pieces, from_x, from_y)
        if p is not piece and p.side == piece.side and can_carry(piece.kind, p.kind)
    ]
    if carried_ids is not None:
        by_id = {p.piece_id: p for p in stackable}
        return [by_id[pid] for pid in carried_ids if pid in by_id]
    if move_stack and is_carrier(piece.kind):
        return stackable
    return []


def apply_move(pieces, side, piece_id, to_x, to_y, capture_mode="occupy", move_stack=True, carried_ids=None):
    """Kiểm tra rồi thực hiện một nước đi. Trả về (mã lỗi, None) hoặc (None, kết quả)."""
    piece = find_piece(pieces, piece_id)
    if piece is None:
        return "PIECE_NOT_FOUND", None
    if piece.side != side:
        return "NOT_YOUR_PIECE", None
    if (to_x, to_y) not in valid_moves(pieces, piece):
        return "ILLEGAL_MOVE", None

    from_x, from_y = piece.x, piece.y
    other_stack = [p for p in pieces_at(pieces, from_x, from_y) if p.side == side and p is not piece]
    enemies = [p for p in pieces_at(pieces, to_x, to_y) if p.side != side]
    primary_target = enemies[0] if enemies else None

    stand_shoot = False
    free_action = False
    commander_cross_duel = False
    moved = []
    captured_ids = []
    promoted_ids = []
    actual_to_x, actual_to_y = to_x, to_y

    if piece.kind == AIR_FORCE:
        can_reach, edge_cell, _, defenders_at_target = can_air_force_reach_target(
            pieces, piece, from_x, from_y, to_x, to_y
        )
        if enemies and primary_target is not None:
            if not can_reach and edge_cell is not None:
                piece.alive = False
                piece.x, piece.y = edge_cell
                actual_to_x, actual_to_y = edge_cell
            elif defenders_at_target and not piece.hero:
                kill_enemies(piece, enemies, promoted_ids)
                captured_ids = [e.piece_id for e in enemies]
                piece.alive = False
                piece.x, piece.y = to_x, to_y
            elif primary_target.kind == AIR_FORCE:
                carried = _resolve_carried(pieces, piece, from_x, from_y, move_stack, carried_ids)
                kill_enemies(piece, enemies, promoted_ids)
                captured_ids = [e.piece_id for e in enemies]
                group = [piece] + carried
                for p in group:
                    p.x, p.y = to_x, to_y
                moved = [p.piece_id for p in group]
            else:
                air_choice = "stand" if is_sea(to_x) else capture_mode
                if air_choice == "stand":
                    stand_shoot = True
                    kill_enemies(piece, enemies, promoted_ids)
                    captured_ids = [e.piece_id for e in enemies]
                else:
                    carried = _resolve_carried(pieces, piece, from_x, from_y, move_stack, carried_ids)
                    kill_enemies(piece, enemies, promoted_ids)
                    captured_ids = [e.piece_id for e in enemies]
                    group = [piece] + carried
                    for p in group:
                        p.x, p.y = to_x, to_y
                    moved = [p.piece_id for p in group]
        elif edge_cell is not None and not piece.hero:
            piece.alive = False
            piece.x, piece.y = edge_cell
            actual_to_x, actual_to_y = edge_cell
        else:
            carried = _resolve_carried(pieces, piece, from_x, from_y, move_stack, carried_ids)
            group = [piece] + carried
            for p in group:
                p.x, p.y = to_x, to_y
            moved = [p.piece_id for p in group]
    else:
        if enemies and primary_target is not None:
            if (
                piece.kind in (ANTI_AIR, ROCKET, WARSHIP)
                and primary_target.kind == AIR_FORCE
                and not primary_target.hero
                and is_within_fire_ring(piece, to_x, to_y)
            ):
                stand_shoot = True
                free_action = True
                kill_enemies(piece, enemies, promoted_ids)
                captured_ids = [e.piece_id for e in enemies]
            else:
                if piece.kind == WARSHIP:
                    is_target_navigable = (to_x <= 2) or is_deep_river(to_x, to_y)
                    is_diagonal_attack = (from_x != to_x) and (from_y != to_y)
                    if primary_target.kind == WARSHIP:
                        stand_shoot = is_diagonal_attack and capture_mode == "stand"
                    elif is_target_navigable and not has_land_on_path(from_x, from_y, to_x, to_y):
                        stand_shoot = False
                    else:
                        stand_shoot = True
                elif is_sea(to_x):
                    stand_shoot = True

                if stand_shoot:
                    kill_enemies(piece, enemies, promoted_ids)
                    captured_ids = [e.piece_id for e in enemies]

        if not stand_shoot:
            if piece.kind == COMMANDER:
                hit_cell, shooter_cmd = find_commander_cross_intersection(
                    pieces, piece, from_x, from_y, to_x, to_y
                )
                if hit_cell is not None and shooter_cmd is not None:
                    piece.x, piece.y = hit_cell
                    piece.alive = False
                    actual_to_x, actual_to_y = hit_cell
                    commander_cross_duel = True

            if not commander_cross_duel:
                carried = _resolve_carried(pieces, piece, from_x, from_y, move_stack, carried_ids)
                if enemies:
                    kill_enemies(piece, enemies, promoted_ids)
                    captured_ids = [e.piece_id for e in enemies]
                group = [piece] + carried
                for p in group:
                    p.x, p.y = to_x, to_y
                moved = [p.piece_id for p in group]

    # Hậu kiểm tra giống FinishTurnAfterMove: tự đưa Tư lệnh vào thế bị chiếu -> phong anh hùng & kết liễu Tư lệnh
    my_cmd = next((p for p in pieces if p.alive and p.side == side and p.kind == COMMANDER), None)
    if my_cmd is not None and (piece is my_cmd or (my_cmd.x == piece.x and my_cmd.y == piece.y)):
        enemy_side = other_side(side)
        checking_enemies = [
            p for p in pieces
            if p.alive and p.side == enemy_side and can_piece_threaten_square(pieces, p, my_cmd.x, my_cmd.y)
        ]
        if checking_enemies:
            to_promote = [
                p for p in checking_enemies
                if not p.hero and p.kind not in (COMMANDER, HEADQUARTER)
            ]
            if to_promote:
                promoted_ids.extend(apply_hero_promotions(to_promote))
            my_cmd.alive = False

    pending_promos = collect_pending_hero_promotions(pieces, side)
    if pending_promos:
        promoted_ids.extend(apply_hero_promotions(pending_promos))

    deployment_remaining = []
    if not free_action:
        deployment_remaining = get_deployment_remaining_ids(
            pieces, piece, from_x, from_y, actual_to_x, actual_to_y, other_stack
        )

    return None, {
        "piece_id": piece_id,
        "from": [from_x, from_y],
        "to": [actual_to_x, actual_to_y],
        "captured": captured_ids,
        "stand_shoot": stand_shoot,
        "moved": moved,
        "attacker_destroyed": not piece.alive,
        "free_action": free_action,
        "commander_cross_duel": commander_cross_duel,
        "promoted": promoted_ids,
        "deployment_remaining": deployment_remaining,
    }


def check_winner(pieces, next_side, deployment_active=False):
    """Gọi sau mỗi nước đi. Trả về (phe thắng, lý do) hoặc (None, None) nếu ván chưa kết thúc."""
    for side in ("red", "blue"):
        alive = [p for p in pieces if p.alive and p.side == side]
        if not any(p.kind == COMMANDER for p in alive):
            return other_side(side), "commander_captured"

    if not deployment_active:
        if not any(valid_moves(pieces, p) for p in pieces if p.alive and p.side == next_side):
            return other_side(next_side), "no_legal_moves"

    return None, None


def calculate_scores(pieces):
    """Tính tổng điểm quân còn sống trên bàn cờ của mỗi phe."""
    red_score = sum(p.score for p in pieces if p.alive and p.side == "red")
    blue_score = sum(p.score for p in pieces if p.alive and p.side == "blue")
    return red_score, blue_score


def score_winner(pieces):
    """Phân định thắng thua theo tổng điểm quân còn sống: trả về (winner, red_score, blue_score)."""
    red_score, blue_score = calculate_scores(pieces)
    if red_score > blue_score:
        return "red", red_score, blue_score
    if blue_score > red_score:
        return "blue", red_score, blue_score
    return None, red_score, blue_score

