
<h1>项目介绍</h1>
基于unity、C#开发的 2D Roguelite 自动射击游戏，还原了《土豆兄弟》的核心循环，包含完整的战斗、商店、波次生存及局外存档系统。<br>
<img width="480" height="320" alt="项目截图" src="https://github.com/user-attachments/assets/890721aa-021b-49ba-a753-19ae2eccace2" />
<img width="480" height="320" alt="项目截图1" src="https://github.com/user-attachments/assets/c512b80b-22a2-4ca4-a1bd-36a4c7f50433" />

**实机演示：https://www.bilibili.com/video/BV1NKCgzwE6b**<br>

**核心技术点**：<br>
**架构解耦**：基于UnityAction/Func泛型重载实现了事件中心(EventCenter)，分离了UI表现层与底层战斗逻辑。<br>
**性能优化**：用Dictionary+List实现对象池，波次开始前分帧预热，复用子弹、敌人与特效，消除战斗中实例化卡顿。<br>
**数据驱动**：用 ScriptableObject 统一管理角色、敌人、波次、武器、道具与升级词条，实现数据与代码分离。<br>
**UI框架**：由UIManager事件驱动编排流转，高频控件仅在数值变化时写入，避免每帧触发Canvas重建。<br>
**数据持久化**：基于JSON实现分阶段本地存档，按波次/商店/升级三节点记录进度，出发前自动备份、重试时回滚。
