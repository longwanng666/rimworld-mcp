export const tools = [
  {
    name: 'mod_check',
    description: '只读检查游戏/Mod 版本、DLL 目标、Harmony 和每条 patch 命中状态。',
    inputSchema: {
      type: 'object',
      properties: {},
      additionalProperties: false
    }
  },
  {
    name: 'world_state',
    description: '殖民地总览：天数、人数、财富、食物可撑天数、电力、当前研究、紧缺项。只读。',
    inputSchema: {
      type: 'object',
      properties: {},
      additionalProperties: false
    }
  },
  {
    name: 'colonists',
    description: '每个殖民者的健康、心情、最擅长的三项技能和当前工作。只读。',
    inputSchema: {
      type: 'object',
      properties: {},
      additionalProperties: false
    }
  },
  {
    name: 'resources',
    description: '按品类汇总食物、医药、零部件、钢铁、木材、白银、布料、化合燃料，并给食物耗尽天数。只读。',
    inputSchema: {
      type: 'object',
      properties: {},
      additionalProperties: false
    }
  },
  {
    name: 'draft',
    description: '征召一名殖民者并走到指定格点；等价于点选小人、按 D 征召、右键目的地。',
    inputSchema: {
      type: 'object',
      properties: {
        colonist: {
          type: 'string',
          description: '殖民者姓名、ThingID 或名单序号。'
        },
        x: {
          type: 'integer',
          description: '目标格点 X 坐标。'
        },
        z: {
          type: 'integer',
          description: '目标格点 Z 坐标。'
        }
      },
      required: ['colonist', 'x', 'z'],
      additionalProperties: false
    }
  },
  {
    name: 'designate',
    description: '对矩形或点列表下达建造/拆除/砍伐/采矿/狩猎/开垦指令；返回影响格数和对象数。',
    inputSchema: {
      type: 'object',
      properties: {
        action: {
          type: 'string',
          enum: ['build', 'deconstruct', 'chop', 'mine', 'hunt', 'grow', 'harvest'],
          description: 'build=蓝图，deconstruct=拆除，chop=砍伐，mine=采矿，hunt=狩猎，grow=开垦种植区，harvest=收获。'
        },
        rect: {
          type: 'object',
          description: '矩形区域，含 x1/z1/x2/z2，闭区间。'
        },
        points: {
          type: 'array',
          description: '地点列表，每项 {x,z}；与 rect 二选一或合用。'
        },
        thing: {
          type: 'string',
          description: '仅 build 使用，建筑 defName，例如 Bed、Wall。'
        },
        stuff: {
          type: 'string',
          description: '仅 build 使用，材料 defName，例如 WoodLog；省略时用默认材料。'
        },
        plant: {
          type: 'string',
          description: '仅 grow 使用，作物 defName，默认 Plant_Potato。'
        },
        rot: {
          type: 'integer',
          description: '仅 build 使用，朝向 0..3，默认 0。'
        }
      },
      required: ['action'],
      additionalProperties: false
    }
  },
  {
    name: 'designations_of',
    description: '只读查询矩形或点列表内已有的标记，按砍伐/采矿/拆除等分组给数量与坐标。',
    inputSchema: {
      type: 'object',
      properties: {
        rect: {
          type: 'object',
          description: '矩形区域，含 x1/z1/x2/z2；省略则查全图。'
        },
        points: {
          type: 'array',
          description: '地点列表，每项 {x,z}；与 rect 二选一。'
        }
      },
      additionalProperties: false
    }
  },
  {
    name: 'camera_jump',
    description: '把镜头居中到指定格，只移动视角，不改地图或单位。',
    inputSchema: {
      type: 'object',
      properties: {
        x: {
          type: 'integer',
          description: '目标格 X。'
        },
        z: {
          type: 'integer',
          description: '目标格 Z。'
        },
        rect: {
          type: 'object',
          description: '可选：同时检查该矩形，列出不可通行/建筑/物品/树/单位格子。'
        }
      },
      required: ['x', 'z'],
      additionalProperties: false
    }
  },
  {
    name: 'find_empty_rect',
    description: '从 nearCell 向外按圈找第一块全空矩形，占用判定与地形扫描一致。',
    inputSchema: {
      type: 'object',
      properties: {
        width: {
          type: 'integer',
          description: '宽度，1..50。'
        },
        height: {
          type: 'integer',
          description: '高度，1..50。'
        },
        nearCell: {
          type: 'object',
          description: '起点 {x,z}，矩形以它为中心附近搜索。'
        }
      },
      required: ['width', 'height', 'nearCell'],
      additionalProperties: false
    }
  },
  {
    name: 'zone_create_stockpile',
    description: '按矩形或点列表创建储存区，可命名和设优先级；返回 zone id 与格数。',
    inputSchema: {
      type: 'object',
      properties: {
        rect: {
          type: 'object',
          description: '矩形区域，含 x1/z1/x2/z2。'
        },
        points: {
          type: 'array',
          description: '地点列表，每项 {x,z}。'
        },
        name: {
          type: 'string',
          description: '区域名。'
        },
        priority: {
          type: 'string',
          enum: ['Low', 'Normal', 'Preferred', 'Important', 'Critical'],
          description: '储存优先级，默认 Normal。'
        }
      },
      additionalProperties: false
    }
  },
  {
    name: 'zone_set_filter',
    description: '修改储存区允许/禁止的物品或类别；返回区域 id、名称和过滤摘要。',
    inputSchema: {
      type: 'object',
      properties: {
        zone: {
          type: 'string',
          description: '#ID、数字 ID 或区域名。'
        },
        mode: {
          type: 'string',
          enum: ['only', 'add', 'remove', 'allow_all', 'disallow_all'],
          description: 'only=清空后只收列出项；add/remove=追加允许/禁止；allow_all/disallow_all=全开/全关。'
        },
        items: {
          type: 'array',
          description: '物品 defName 列表，例如 ["WoodLog","Steel"]。'
        },
        categories: {
          type: 'array',
          description: '类别 defName 列表，例如 ["ResourcesRaw"]。'
        }
      },
      required: ['zone', 'mode'],
      additionalProperties: false
    }
  },
  {
    name: 'zone_list',
    description: '列出所有储存区的 rect、全部 cells、名称、格数、优先级和过滤摘要。',
    inputSchema: {
      type: 'object',
      properties: {},
      additionalProperties: false
    }
  },
  {
    name: 'zone_rename',
    description: '重命名一个储存区，返回旧名和新名。',
    inputSchema: {
      type: 'object',
      properties: {
        zoneId: {
          type: 'string',
          description: '#ID、数字 ID 或区域名。'
        },
        newName: {
          type: 'string',
          description: '新名字。'
        }
      },
      required: ['zoneId', 'newName'],
      additionalProperties: false
    }
  },
  {
    name: 'zone_remove',
    description: '删除一个储存区；区内的物品应保留在原地。',
    inputSchema: {
      type: 'object',
      properties: {
        zoneId: {
          type: 'string',
          description: '#ID、数字 ID 或区域名。'
        }
      },
      required: ['zoneId'],
      additionalProperties: false
    }
  },
  {
    name: 'zone_expand',
    description: '把储存区扩到包含指定矩形；新增格有占用则报错并列出冲突。',
    inputSchema: {
      type: 'object',
      properties: {
        zoneId: {
          type: 'string',
          description: '#ID、数字 ID 或区域名。'
        },
        rect: {
          type: 'object',
          description: '矩形区域，含 x1/z1/x2/z2。'
        }
      },
      required: ['zoneId', 'rect'],
      additionalProperties: false
    }
  },
  {
    name: 'zone_shrink',
    description: '把储存区缩到指定矩形以内；移除的格子不销毁物品。',
    inputSchema: {
      type: 'object',
      properties: {
        zoneId: {
          type: 'string',
          description: '#ID、数字 ID 或区域名。'
        },
        rect: {
          type: 'object',
          description: '矩形区域，含 x1/z1/x2/z2。'
        }
      },
      required: ['zoneId', 'rect'],
      additionalProperties: false
    }
  },
  {
    name: 'pawn_work_debug',
    description: '只读诊断工作设置：loadID、GetPriority、priorities 数组前 20、对象同一性。',
    inputSchema: {
      type: 'object',
      properties: {
        pawnId: {
          type: 'string',
          description: '殖民者 id（支持 d-216）、数字 id 或全名。'
        }
      },
      required: ['pawnId'],
      additionalProperties: false
    }
  },
  {
    name: 'pawn_work_list',
    description: '只读列出指定殖民者的全部工作类型、优先级和是否可做。',
    inputSchema: {
      type: 'object',
      properties: {
        pawnId: {
          type: 'string',
          description: '殖民者 id（支持 d-216）、数字 id 或全名。'
        }
      },
      required: ['pawnId'],
      additionalProperties: false
    }
  },
  {
    name: 'pawn_set_work_priority',
    description: '设置指定殖民者某项工作的优先级 0..4；0 为禁用。',
    inputSchema: {
      type: 'object',
      properties: {
        pawnId: {
          type: 'string',
          description: '殖民者 id（支持 d-216）、数字 id 或全名。'
        },
        workType: {
          type: 'string',
          description: 'WorkTypeDef 的 defName 或中文 label。'
        },
        priority: {
          type: 'integer',
          description: '0..4；0 为禁用。'
        }
      },
      required: ['pawnId', 'workType', 'priority'],
      additionalProperties: false
    }
  },
  {
    name: 'work_priorities',
    description: '读取全部殖民者或指定殖民者的工作优先级矩阵；X 表示不可从事/无优先级。',
    inputSchema: {
      type: 'object',
      properties: {
        pawnId: {
          type: 'string',
          description: '可选：殖民者 ID、姓名或名单序号；省略返回全部。'
        }
      },
      additionalProperties: false
    }
  },
  {
    name: 'work_set_priority',
    description: '设置指定殖民者某个原版 WorkTypeDef 的优先级 0..4，回执含旧值→新值。',
    inputSchema: {
      type: 'object',
      properties: {
        pawnId: {
          type: 'string',
          description: '殖民者 ID、姓名或名单序号。'
        },
        workType: {
          type: 'string',
          description: 'WorkTypeDef 的 defName，例如 Construction、Growing。'
        },
        priority: {
          type: 'integer',
          description: '0..4；0 表示不做。'
        }
      },
      required: ['pawnId', 'workType', 'priority'],
      additionalProperties: false
    }
  },
  {
    name: 'game_speed',
    description: '读取或设置游戏速度：pause/1/2/3，回执含实际档位和游戏时间。',
    inputSchema: {
      type: 'object',
      properties: {
        speed: {
          type: 'string',
          enum: ['pause', '1', '2', '3'],
          description: '省略则只读当前档位。'
        }
      },
      additionalProperties: false
    }
  },
  {
    name: 'research_list',
    description: '当前研究项目、进度，以及当前可选研究项的成本/剩余 workLeft；已完成只给数量。',
    inputSchema: {
      type: 'object',
      properties: {},
      additionalProperties: false
    }
  },
  {
    name: 'research_set',
    description: '把前置已满足且未完成的研究设为当前项目；失败时明确报原因。',
    inputSchema: {
      type: 'object',
      properties: {
        defName: {
          type: 'string',
          description: 'ResearchProjectDef 的 defName，例如 Electricity。'
        }
      },
      required: ['defName'],
      additionalProperties: false
    }
  },
  {
    name: 'buildable_list',
    description: '当前地图可建造建筑清单，最多 12 项；含类别、材料、解锁状态和成本量级。',
    inputSchema: {
      type: 'object',
      properties: {},
      additionalProperties: false
    }
  },
  {
    name: 'build_at',
    description: '在指定位置或宽高区域放建筑蓝图；检查材料库存与放置合法性。',
    inputSchema: {
      type: 'object',
      properties: {
        defName: {
          type: 'string',
          description: 'ThingDef 的 defName，例如 Wall、Bed、ShipEngine。'
        },
        x: {
          type: 'integer',
          description: '起始格 X。'
        },
        z: {
          type: 'integer',
          description: '起始格 Z；也接受 y 作为别名。'
        },
        width: {
          type: 'integer',
          description: '可选，区域宽，默认 1，上限 20。'
        },
        height: {
          type: 'integer',
          description: '可选，区域高，默认 1，上限 20。'
        },
        material: {
          type: 'string',
          description: '可选，材料 defName，例如 WoodLog、Steel。'
        },
        count: {
          type: 'integer',
          description: '可选，最多放置多少个蓝图，默认区域格数，上限 25。'
        }
      },
      required: ['defName', 'x', 'z'],
      additionalProperties: false
    }
  },
  {
    name: 'trade_list',
    description: '只读列出当前可交易对象：轨道商船、来访商队、路过商队、附近定居点。',
    inputSchema: {
      type: 'object',
      properties: {},
      additionalProperties: false
    }
  },
  {
    name: 'trade_offer',
    description: '只读列出指定对象的卖货与收货，最多 20 项；不成交、不改库存。',
    inputSchema: {
      type: 'object',
      properties: {
        id: {
          type: 'string',
          description: 'trade_list 返回的 id，例如 ship:xxx。'
        },
        name: {
          type: 'string',
          description: '也可用对象名字。'
        },
        traderId: {
          type: 'string',
          description: '可选；有商船时用它，按买入价升序列前 15 条并给买卖价和库存。'
        }
      },
      additionalProperties: false
    }
  },
  {
    name: 'trade_execute',
    description: '按交易清单价格做账买/卖；一次一种物品，回执 nativeTrade: false。',
    inputSchema: {
      type: 'object',
      properties: {
        side: {
          type: 'string',
          description: 'buy 或 sell。'
        },
        item: {
          type: 'string',
          description: '物品中文名或 defName。'
        },
        count: {
          type: 'integer',
          description: '成交数量，必须大于 0。'
        },
        traderId: {
          type: 'string',
          description: '可选，有多个交易对象时指定。'
        }
      },
      required: ['side', 'item', 'count'],
      additionalProperties: false
    }
  },
  {
    name: 'caravan_list',
    description: '只读列出玩家远征队的成员、驮兽、载重、位置、目的地和预计抵达天数。',
    inputSchema: {
      type: 'object',
      properties: {},
      additionalProperties: false
    }
  },
  {
    name: 'world_targets',
    description: '只读列出世界图上可派远征的定居点、废墟、事件点，含距离、敌对和已知状态。',
    inputSchema: {
      type: 'object',
      properties: {},
      additionalProperties: false
    }
  },
  {
    name: 'caravan_estimate',
    description: '只计算到目标点的往返天数、食物/医药和负重是否够；不派远征、不改库存。',
    inputSchema: {
      type: 'object',
      properties: {
        target: {
          type: 'string',
          description: 'world_targets 返回的 id，例如 settlement:12。'
        },
        people: {
          type: 'integer',
          description: '随行人数，默认 3，范围 1..20。'
        }
      },
      required: ['target'],
      additionalProperties: false
    }
  },
  {
    name: 'food_inventory',
    description: '只读列出地图可食物品的种类、总数量、总营养和总重量。',
    inputSchema: {
      type: 'object',
      properties: {},
      additionalProperties: false
    }
  },
  {
    name: 'neutral_targets',
    description: '只读列出非敌对目标（动物/中立单位），最多 20 个，优先视野内。',
    inputSchema: {
      type: 'object',
      properties: {
        radius: {
          type: 'integer',
          description: '可选，离地图中心的半径，0 表示全图。'
        },
        kind: {
          type: 'string',
          description: '可选，按 defName 或显示名过滤，如 Elephant。'
        },
        centerId: {
          type: 'string',
          description: '可选，以该殖民者 id 或名字为圆心；不给则地图中心。'
        }
      },
      additionalProperties: false
    }
  },
  {
    name: 'threats',
    description: '只读摘要本图敌对目标和发狂动物，按离殖民地中心距离排序。',
    inputSchema: {
      type: 'object',
      properties: {},
      additionalProperties: false
    }
  },
  {
    name: 'battle_state',
    description: '只读回答当前是否战斗、我方状态和最近敌人距离。',
    inputSchema: {
      type: 'object',
      properties: {},
      additionalProperties: false
    }
  },
  {
    name: 'attack',
    description: '对指定敌对目标下达攻击；不在射程内先移动接敌。需已征召。',
    inputSchema: {
      type: 'object',
      properties: {
        attackerId: {
          type: 'integer',
          description: '已征召殖民者的 id。'
        },
        targetId: {
          type: 'integer',
          description: '敌对小人或敌对建筑的 id。'
        }
      },
      required: ['attackerId', 'targetId'],
      additionalProperties: false
    }
  },
  {
    name: 'caravan_trade_list',
    description: '只读列出当前远征队所在据点/商队的可买项与可卖项。',
    inputSchema: {
      type: 'object',
      properties: {
        caravanId: {
          type: 'string',
          description: '可选，远征队 id；不给则第一支。'
        }
      },
      additionalProperties: false
    }
  },
  {
    name: 'caravan_trade_execute',
    description: '在远征队所在据点做账买/卖；回执 nativeTrade: false。',
    inputSchema: {
      type: 'object',
      properties: {
        side: {
          type: 'string',
          description: 'buy 或 sell'
        },
        item: {
          type: 'string',
          description: '物品名或 defName'
        },
        count: {
          type: 'integer',
          description: '数量'
        },
        caravanId: {
          type: 'string',
          description: '可选，远征队 id'
        }
      },
      required: ['side', 'item', 'count'],
      additionalProperties: false
    }
  },
  {
    name: 'caravan_inventory',
    description: '只读列出指定远征队队内每类物品的份数和总重，并对照载重显示。',
    inputSchema: {
      type: 'object',
      properties: {
        id: {
          type: 'string',
          description: 'caravan_list 返回的 id，例如 caravan:97。'
        }
      },
      required: ['id'],
      additionalProperties: false
    }
  },
  {
    name: 'item_search',
    description: '只读按物品查地图存量和所有玩家远征队内数量/重量。',
    inputSchema: {
      type: 'object',
      properties: {
        defName: {
          type: 'string',
          description: '物品 defName 或显示名，例如 MealSurvivalPack。'
        }
      },
      required: ['defName'],
      additionalProperties: false
    }
  },
  {
    name: 'caravan_send',
    description: '校验后派远征队到 world_targets 目标；dryRun 只校验不派出。',
    inputSchema: {
      type: 'object',
      properties: {
        target: {
          type: 'string',
          description: 'world_targets 返回的目标 id。'
        },
        members: {
          type: 'array',
          description: '必须显式给出的殖民者 id 数组。'
        },
        food: {
          type: 'integer',
          description: '带走的食物营养数（不是份数）。'
        },
        medicine: {
          type: 'integer',
          description: '带走的医药数量。'
        },
        silver: {
          type: 'integer',
          description: '可选，随身携带的白银数量。'
        },
        items: {
          type: 'array',
          description: '可选，随身物品数组，每项 {defName, count}。'
        },
        dryRun: {
          type: 'boolean',
          description: 'true 只校验并打印计划，不派出。'
        }
      },
      required: ['target', 'members', 'food', 'medicine', 'dryRun'],
      additionalProperties: false
    }
  }
];

export const serverInfo = {
  name: 'rimworld-mcp',
  version: '0.19.0'
};
