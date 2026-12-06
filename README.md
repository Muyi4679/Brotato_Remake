<h1>项目介绍</h1>
基于unity、C#开发的 2D Roguelite 自动射击游戏，深度还原了《土豆兄弟》的核心循环，包含完整的战斗、商店、波次生存及局外存档系统。<br>

**实机演示：https://www.bilibili.com/video/BV1NKCgzwE6b**<br>

**核心技术点**：<br>
**架构解耦**：基于 C#，使用Action和泛型等实现了事件中心(EventCenter)，分离了UI表现层与底层战斗逻辑。<br>
**性能优化**：使用队列Queue构建泛型对象池，复用高频生成的子弹与敌人，大幅降低 GC 卡顿。<br>
**数据驱动**：使用 ScriptableObject统一管理武器、敌人波次和道具配置，实现数据与代码分离。<br>
**UI框架**：独立搭建 UGUI 框架，实现 Canvas 动静分离，降低网格重建（Rebuild）开销。<br>
**底层机制**：统一封装单例基类管理 Manager，结合协程与生命周期规范，避免事件泄漏与空引用。<br>
**数据持久化**：基于JSON实现本地存档，
