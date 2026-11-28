## 0.15.2

- `trade_offer` 同时给基价与实际成交价，可卖价走 `Tradeable.GetPriceFor(PlayerSells)`。
- 新增 `caravan_trade_list` / `caravan_trade_execute`，远征队所在据点/商队做账交易，回执 `nativeTrade: false`。
- `buildable_list` 阶段排序保持；`food_inventory` 尸体口径已在手册写清。
# Changelog

## 0.15.1

- 修正 `trade_offer` 的收货说明：原来的「收货清单」实际是 `ColonyThingsWillingToBuy` 返回的当前库存可卖物，不是商人的收货品类。
- 新增「收货品类」：从 `TraderKindDef.stockGenerators` 的 `StockGenerator_Buy*` 读取，例如批发商为 `BuyExpensiveSimple`、`Art`、`MusicalInstrument`、`GravshipUpgrade`。
- 当前殖民者可卖项单独标注，最多 10 条。

## 0.15.0

- `trade_execute` 改为模块内做账：按交易清单价格扣/加地图白银，按数量加/减地图物品，回执明确 `nativeTrade: false`。
- 成交后强制核对白银、物品和地图实际数量；对账不符报错并尝试回滚。
- 不再调用 `TradeDeal.TryExecute` 冒充原生成交。
- 买入验收通过：木材 ×50，单价 1.68，应付 84 白银；白银 800→716，木材 300→350；`resources` 一致。

## 0.14.5

- 已知失败：`trade_execute` 用 `ForceTo` / `ForceToSource` / `ForceToDestination` / `AdjustTo` / `AdjustBy` 五种 setter 预检 `CountPostDealFor`，其中一种能让预检对上，但 `TradeDeal.TryExecute` 实际没有转移任何东西，随后被成交后对账拦截。
- 结论：预检“通过”不等于原生成交，不能据此判断原生路径已通。
