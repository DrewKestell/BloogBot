using BloogBot.AI.SharedStates;
using BloogBot.Game;
using BloogBot.Game.Enums;
using BloogBot.UI;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace BloogBot.AI
{
    public abstract class Bot
    {
        readonly Stack<IBotState> botStates = new Stack<IBotState>();
        readonly Stopwatch stopwatch = new Stopwatch();

        bool running;
        bool retrievingCorpse;

        Type currentState;
        Type lastLoggedState;
        int currentStateStartTime;
        Position currentPosition;
        int currentPositionStartTime;
        Position teleportCheckPosition;
        bool isFalling;
        int currentLevel;

        Action stopCallback;

        public bool Running() => running;

        public void Stop()
        {
            running = false;
            retrievingCorpse = false;
            isFalling = false;
            currentLevel = 0;
            currentState = null;
            lastLoggedState = null;

            while (botStates.Count > 0)
            {
                botStates.Pop();
            }

            Wait.RemoveAll();

            stopCallback?.Invoke();
        }

        public void Login(IDependencyContainer container, Action stopCallback)
        {
            this.stopCallback = stopCallback;

            try
            {
                running = true;

                ThreadSynchronizer.RunOnMainThread(() =>
                {
                    botStates.Push(new LoginState(botStates, container, onLoginComplete: () =>
                    {
                        currentLevel = ObjectManager.Player.Level;

                        switch (container.BotSettings.LastUsedBotType)
                        {
                            case BotSettings.BotType.Grinding:
                                botStates.Push(new GrindState(botStates, container));
                                break;
                            case BotSettings.BotType.Powerlevel:
                                botStates.Push(new PowerlevelState(botStates, container));
                                break;
                            case BotSettings.BotType.Gathering:
                                botStates.Push(new GatherState(botStates, container));
                                break;
                        }

                        currentState = botStates.Peek().GetType();
                        lastLoggedState = currentState;
                        currentStateStartTime = Environment.TickCount;
                        currentPosition = ObjectManager.Player.Position;
                        currentPositionStartTime = Environment.TickCount;
                        teleportCheckPosition = ObjectManager.Player.Position;

                        if (container.BotSettings.LastUsedBotType != BotSettings.BotType.Gathering)
                        {
                            container.CheckForTravelPath(botStates, false);
                        }
                    }));
                });

                StartInternal(container);
            }
            catch (Exception e)
            {
                Logger.Log(e);
            }
        }

        public void Start(IDependencyContainer container, Action stopCallback)
        {
            this.stopCallback = stopCallback;

            try
            {
                running = true;

                ThreadSynchronizer.RunOnMainThread(() =>
                {
                    if (!ObjectManager.RefreshPlayer())
                    {
                        Stop();
                        return;
                    }

                    container.BotSettings.LastUsedBotType = BotSettings.BotType.Grinding;

                    currentLevel = ObjectManager.Player.Level;

                    botStates.Push(new GrindState(botStates, container));

                    currentState = botStates.Peek().GetType();
                    lastLoggedState = currentState;
                    currentStateStartTime = Environment.TickCount;
                    currentPosition = ObjectManager.Player.Position;
                    currentPositionStartTime = Environment.TickCount;
                    teleportCheckPosition = ObjectManager.Player.Position;
                });

                if (!running)
                    return;

                container.CheckForTravelPath(botStates, false);
                StartInternal(container);
            }
            catch (Exception e)
            {
                Logger.Log(e);
            }
        }

        public void Travel(IDependencyContainer container, bool reverseTravelPath, Action callback)
        {
            try
            {
                running = true;

                var waypoints = container
                    .BotSettings
                    .CurrentTravelPath
                    .Waypoints;

                if (reverseTravelPath)
                    waypoints = waypoints.Reverse().ToArray();

                ThreadSynchronizer.RunOnMainThread(() =>
                {
                    if (!ObjectManager.RefreshPlayer())
                    {
                        Stop();
                        return;
                    }

                    var closestWaypoint = waypoints
                        .OrderBy(w => w.DistanceTo(ObjectManager.Player.Position))
                        .First();

                    var startingIndex = waypoints
                        .ToList()
                        .IndexOf(closestWaypoint);

                    currentLevel = ObjectManager.Player.Level;

                    void callbackInternal()
                    {
                        running = false;
                        currentState = null;
                        lastLoggedState = null;
                        currentPosition = null;
                        callback();
                    }

                    botStates.Push(new TravelState(botStates, container, waypoints, startingIndex, callbackInternal));
                    botStates.Push(new MoveToPositionState(botStates, container, closestWaypoint));

                    currentState = botStates.Peek().GetType();
                    lastLoggedState = currentState;
                    currentStateStartTime = Environment.TickCount;
                    currentPosition = ObjectManager.Player.Position;
                    currentPositionStartTime = Environment.TickCount;
                    teleportCheckPosition = ObjectManager.Player.Position;
                });

                if (!running)
                    return;

                StartInternal(container);
            }
            catch (Exception e)
            {
                Logger.Log(e);
            }
        }

        public void StartPowerlevel(IDependencyContainer container, Action stopCallback)
        {
            this.stopCallback = stopCallback;

            try
            {
                running = true;

                ThreadSynchronizer.RunOnMainThread(() =>
                {
                    if (!ObjectManager.RefreshPlayer())
                    {
                        Stop();
                        return;
                    }

                    container.BotSettings.LastUsedBotType = BotSettings.BotType.Powerlevel;

                    botStates.Push(new PowerlevelState(botStates, container));

                    currentState = botStates.Peek().GetType();
                    lastLoggedState = currentState;
                    currentStateStartTime = Environment.TickCount;
                    currentPosition = ObjectManager.Player.Position;
                    currentPositionStartTime = Environment.TickCount;
                    teleportCheckPosition = ObjectManager.Player.Position;
                });

                if (!running)
                    return;

                StartPowerlevelInternal(container);
            }
            catch (Exception e)
            {
                Logger.Log(e);
            }
        }

        public void StartGathering(IDependencyContainer container, Action stopCallback)
        {
            this.stopCallback = stopCallback;

            try
            {
                running = true;

                ThreadSynchronizer.RunOnMainThread(() =>
                {
                    if (!ObjectManager.RefreshPlayer())
                    {
                        Stop();
                        return;
                    }

                    container.BotSettings.LastUsedBotType = BotSettings.BotType.Gathering;

                    botStates.Push(new GatherState(botStates, container));

                    currentState = botStates.Peek().GetType();
                    lastLoggedState = currentState;
                    currentStateStartTime = Environment.TickCount;
                    currentPosition = ObjectManager.Player.Position;
                    currentPositionStartTime = Environment.TickCount;
                    teleportCheckPosition = ObjectManager.Player.Position;
                });

                if (!running)
                    return;

                StartInternal(container);
            }
            catch (Exception e)
            {
                Logger.Log(e);
            }
        }

        async void StartPowerlevelInternal(IDependencyContainer container)
        {
            while (running)
            {
                try
                {
                    stopwatch.Restart();

                    ThreadSynchronizer.RunOnMainThread(() =>
                    {
                        if (botStates.Count() == 0)
                        {
                            Stop();
                            return;
                        }

                        if (!ObjectManager.RefreshPlayer())
                            return;

                        var player = ObjectManager.Player;
                        player.AntiAfk();

                        if (player.IsFalling)
                        {
                            container.DisableTeleportChecker = true;
                            isFalling = true;
                        }

                        if (retrievingCorpse && player.IsAlive)
                        {
                            player.StopAllMovement();
                            PopStackToBaseState();
                            container.DisableTeleportChecker = false;
                            teleportCheckPosition = player.Position;
                            currentPosition = player.Position;
                            currentPositionStartTime = Environment.TickCount;
                        }

                        if (player.Position.DistanceTo(teleportCheckPosition) > 10 && !container.DisableTeleportChecker && container.BotSettings.UseTeleportKillswitch)
                        {
                            DiscordClientWrapper.TeleportAlert(player.Name);
                            Stop();
                            return;
                        }
                        teleportCheckPosition = player.Position;

                        if (isFalling && !player.IsFalling)
                        {
                            container.DisableTeleportChecker = false;
                            isFalling = false;
                        }

                        var topState = botStates.Count > 0 ? botStates.Peek() : null;
                        if (topState is GrindState || topState is PowerlevelState || topState is GatherState)
                        {
                            if (retrievingCorpse)
                            {
                                botStates.Push(container.CreateRestState(botStates, container));
                            }
                            else
                            {
                                container.RunningErrands = false;
                            }

                            retrievingCorpse = false;
                        }

                        UpdateCurrentState();

                        // if the player has been stuck in the same state for more than 5 minutes
                        if (currentState != null && Environment.TickCount - currentStateStartTime > 300000 && currentState != typeof(TravelState) && container.BotSettings.UseStuckInStateKillswitch)
                        {
                            var msg = $"Hey, it's {player.Name}, and I need help! I've been stuck in the {currentState.Name} for over 5 minutes. I'm stopping for now.";
                            LogToFile(msg);
                            DiscordClientWrapper.SendMessage(msg);
                            Stop();
                            return;
                        }

                        // if the player has been stuck in the same position for more than 5 minutes
                        if (Environment.TickCount - currentPositionStartTime > 300000 && container.BotSettings.UseStuckInPositionKillswitch)
                        {
                            var msg = $"Hey, it's {player.Name}, and I need help! I've been stuck in the same position for over 5 minutes. I'm stopping for now.";
                            LogToFile(msg);
                            DiscordClientWrapper.SendMessage(msg);
                            Stop();
                            return;
                        }
                        if (player.Position.DistanceTo(currentPosition) > 10)
                        {
                            currentPosition = player.Position;
                            currentPositionStartTime = Environment.TickCount;
                        }

                        // if the player dies
                        if ((player.Health <= 0 || player.InGhostForm) && !retrievingCorpse)
                        {
                            PopStackToBaseState();

                            retrievingCorpse = true;
                            container.RunningErrands = true;

                            container.DisableTeleportChecker = true;

                            botStates.Push(new RetrieveCorpseState(botStates, container));
                            botStates.Push(new MoveToCorpseState(botStates, container));
                            botStates.Push(new ReleaseCorpseState(botStates, container));

                            return;
                        }

                        var currentHotspot = container.GetCurrentHotspot();

                        // if equipment needs to be repaired
                        int mainhandDurability = Inventory.GetEquippedItem(EquipSlot.MainHand)?.DurabilityPercentage ?? 100;
                        int offhandDurability = Inventory.GetEquippedItem(EquipSlot.Ranged)?.DurabilityPercentage ?? 100;

                        // offhand throwns don't have durability, but instead register `-2147483648`.
                        // This is a workaround to prevent that from causing us to get caught in a loop.
                        // We default to a durability value of 100 for items that are null because 100 will register them as not needing repaired.
                        if ((mainhandDurability <= 20 && mainhandDurability > -1 || (offhandDurability <= 20 && offhandDurability > -1)) && currentHotspot.RepairVendor != null && !container.RunningErrands)
                        {
                            ShapeshiftToHumanForm(container);
                            PopStackToBaseState();

                            container.RunningErrands = true;

                            if (currentHotspot.TravelPath != null)
                            {
                                botStates.Push(new TravelState(botStates, container, currentHotspot.TravelPath.Waypoints, 0));
                                botStates.Push(new MoveToPositionState(botStates, container, currentHotspot.TravelPath.Waypoints[0]));
                            }

                            botStates.Push(new RepairEquipmentState(botStates, container, currentHotspot.RepairVendor.Name));
                            botStates.Push(new MoveToPositionState(botStates, container, currentHotspot.RepairVendor.Position));
                            container.CheckForTravelPath(botStates, true);
                        }

                        if (botStates.Count > 0)
                        {
                            container.Probe.CurrentState = botStates.Peek()?.GetType().Name;
                            botStates.Peek()?.Update();
                        }
                    });

                    await Task.Delay(25);

                    container.Probe.UpdateLatency = $"{stopwatch.ElapsedMilliseconds}ms";
                }
                catch (Exception e)
                {
                    Logger.Log(e + "\n");
                }
            }
        }

        async void StartInternal(IDependencyContainer container)
        {
            while (running)
            {
                try
                {
                    stopwatch.Restart();

                    ThreadSynchronizer.RunOnMainThread(() =>
                    {
                        // If we are disconnected, try logging in.
                        if (LoginState.ShouldLogin() &&
                            (botStates.Count == 0 || !(botStates.Peek() is LoginState)))
                        {
                            // We need to clear all states because some references are no longer
                            // valid.
                            botStates.Clear();
                            retrievingCorpse = false;
                            switch (container.BotSettings.LastUsedBotType)
                            {
                                case BotSettings.BotType.Grinding:
                                    botStates.Push(new GrindState(botStates, container));
                                    break;
                                case BotSettings.BotType.Powerlevel:
                                    botStates.Push(new PowerlevelState(botStates, container));
                                    break;
                                case BotSettings.BotType.Gathering:
                                    botStates.Push(new GatherState(botStates, container));
                                    break;
                            }

                            // Go to login state.
                            botStates.Push(new LoginState(botStates, container));
                        }

                        if (botStates.Count() == 0)
                        {
                            Stop();
                            return;
                        }

                        // If we are logging in, just call update here and skip everything else
                        // because most stuff will fail due to invalid references.
                        if (botStates.Peek() is LoginState)
                        {
                            botStates.Peek().Update();
                            return;
                        }

                        if (!ObjectManager.RefreshPlayer())
                            return;

                        var player = ObjectManager.Player;

                        if (player.Level > currentLevel)
                        {
                            currentLevel = player.Level;
                            DiscordClientWrapper.SendMessage($"Ding! {player.Name} is now level {player.Level}!");
                        }

                        player.AntiAfk();

                        if (container.UpdatePlayerTrackers())
                        {
                            Stop();
                            return;
                        }

                        if (player.IsFalling)
                        {
                            container.DisableTeleportChecker = true;
                            isFalling = true;
                        }

                        if (retrievingCorpse && player.IsAlive)
                        {
                            player.StopAllMovement();
                            PopStackToBaseState();
                            container.DisableTeleportChecker = false;
                            teleportCheckPosition = player.Position;
                            currentPosition = player.Position;
                            currentPositionStartTime = Environment.TickCount;
                        }

                        if (player.Position.DistanceTo(teleportCheckPosition) > 5 && !container.DisableTeleportChecker && container.BotSettings.UseTeleportKillswitch)
                        {
                            DiscordClientWrapper.TeleportAlert(player.Name);
                            Stop();
                            return;
                        }
                        teleportCheckPosition = player.Position;

                        if (isFalling && !player.IsFalling)
                        {
                            container.DisableTeleportChecker = false;
                            isFalling = false;
                        }

                        var topState = botStates.Count > 0 ? botStates.Peek() : null;
                        if (topState is GrindState || topState is PowerlevelState || topState is GatherState)
                        {
                            if (retrievingCorpse)
                            {
                                // We just resurrected. Let's rest.
                                botStates.Push(container.CreateRestState(botStates, container));
                            }
                            else
                            {
                                // Keep RunningErrands=true until we are done resting. This makes
                                // sure we are ready to fight before we start running towards
                                // vendors, in the case equipment needs repair or inventory is
                                // full.
                                container.RunningErrands = false;
                            }

                            retrievingCorpse = false;
                        }

                        UpdateCurrentState();

                        // if the player has been stuck in the same state for more than 5 minutes
                        if (currentState != null && Environment.TickCount - currentStateStartTime > 300000 && currentState != typeof(TravelState) && container.BotSettings.UseStuckInStateKillswitch)
                        {
                            var msg = $"Hey, it's {player.Name}, and I need help! I've been stuck in the {currentState.Name} for over 5 minutes. I'm stopping for now.";
                            LogToFile(msg);
                            DiscordClientWrapper.SendMessage(msg);
                            Stop();
                            return;
                        }

                        // if the player has been stuck in the same position for more than 5 minutes
                        if (Environment.TickCount - currentPositionStartTime > 300000 && container.BotSettings.UseStuckInPositionKillswitch)
                        {
                            var msg = $"Hey, it's {player.Name}, and I need help! I've been stuck in the same position for over 5 minutes. I'm stopping for now.";
                            LogToFile(msg);
                            DiscordClientWrapper.SendMessage(msg);
                            Stop();
                            return;
                        }
                        if (player.Position.DistanceTo(currentPosition) > 10)
                        {
                            currentPosition = player.Position;
                            currentPositionStartTime = Environment.TickCount;
                        }

                        // if the player dies
                        if ((player.Health <= 0 || player.InGhostForm) && !retrievingCorpse)
                        {
                            PopStackToBaseState();

                            retrievingCorpse = true;
                            container.RunningErrands = true;

                            container.DisableTeleportChecker = true;

                            botStates.Push(new RetrieveCorpseState(botStates, container));
                            botStates.Push(new MoveToCorpseState(botStates, container));
                            botStates.Push(new ReleaseCorpseState(botStates, container));

                            // Stop checking anything else. We can't do anything while dead.
                            return;
                        }

                        var currentHotspot = container.GetCurrentHotspot();
                        if (botStates.LastOrDefault() is GrindState && currentHotspot != null)
                        {
                            // if equipment needs to be repaired
                            int mainhandDurability = Inventory.GetEquippedItem(EquipSlot.MainHand)?.DurabilityPercentage ?? 100;
                            int offhandDurability = Inventory.GetEquippedItem(EquipSlot.Ranged)?.DurabilityPercentage ?? 100;

                            // offhand throwns don't have durability, but instead register `-2147483648`.
                            // This is a workaround to prevent that from causing us to get caught in a loop.
                            // We default to a durability value of 100 for items that are null because 100 will register them as not needing repaired.
                            if ((mainhandDurability <= 20 && mainhandDurability > -1 || (offhandDurability <= 20 && offhandDurability > -1)) && currentHotspot.RepairVendor != null && !container.RunningErrands)
                            {
                                ShapeshiftToHumanForm(container);
                                PopStackToBaseState();

                                container.RunningErrands = true;

                                if (currentHotspot.TravelPath != null)
                                {
                                    botStates.Push(new TravelState(botStates, container, currentHotspot.TravelPath.Waypoints, 0));
                                    botStates.Push(new MoveToPositionState(botStates, container, currentHotspot.TravelPath.Waypoints[0]));
                                }

                                // Since we are repairing, might as well sell items.
                                botStates.Push(new SellItemsState(botStates, container, currentHotspot.RepairVendor.Name));

                                botStates.Push(new RepairEquipmentState(botStates, container, currentHotspot.RepairVendor.Name));
                                botStates.Push(new MoveToPositionState(botStates, container, currentHotspot.RepairVendor.Position));
                                container.CheckForTravelPath(botStates, true);
                            }

                            // if inventory is full
                            if (Inventory.CountFreeSlots(false) == 0 &&
                                (
                                    // We can sell items at any of them.
                                    currentHotspot.Innkeeper != null ||
                                    currentHotspot.RepairVendor != null ||
                                    currentHotspot.AmmoVendor != null
                                ) &&
                                !container.RunningErrands)
                            {
                                ShapeshiftToHumanForm(container);
                                PopStackToBaseState();

                                container.RunningErrands = true;

                                if (currentHotspot.TravelPath != null)
                                {
                                    botStates.Push(new TravelState(botStates, container, currentHotspot.TravelPath.Waypoints, 0));
                                    botStates.Push(new MoveToPositionState(botStates, container, currentHotspot.TravelPath.Waypoints[0]));
                                }

                                // Find a vendor to sell items.
                                Npc vendor = currentHotspot.Innkeeper;
                                if (vendor == null)
                                {
                                    vendor = currentHotspot.RepairVendor;
                                }
                                if (vendor == null)
                                {
                                    vendor = currentHotspot.AmmoVendor;
                                }

                                botStates.Push(new SellItemsState(botStates, container, vendor.Name));
                                botStates.Push(new MoveToPositionState(botStates, container, vendor.Position));
                                container.CheckForTravelPath(botStates, true);
                            }
                        }

                        if (botStates.Count > 0)
                        {
                            container.Probe.CurrentState = botStates.Peek()?.GetType().Name;
                            botStates.Peek()?.Update();
                        }
                    });

                    await Task.Delay(50);

                    container.Probe.UpdateLatency = $"{stopwatch.ElapsedMilliseconds}ms";
                }
                catch (Exception e)
                {
                    Logger.Log(e + "\n");
                }
            }
        }

        void LogToFile(string text)
        {
            var dir = Path.GetDirectoryName(Assembly.GetAssembly(typeof(MainViewModel)).CodeBase);
            var path = new UriBuilder(dir).Path;
            var file = Path.Combine(path, "StuckLog.txt");

            using (var sw = File.AppendText(file))
            {
                sw.WriteLine(text);
            }
        }

        void ShapeshiftToHumanForm(IDependencyContainer container)
        {
            if (ObjectManager.Player.Class == Class.Druid && ObjectManager.Player.CurrentShapeshiftForm == "Bear Form")
                ObjectManager.Player.LuaCall("CastSpellByName('Bear Form')");
            if (ObjectManager.Player.Class == Class.Druid && ObjectManager.Player.CurrentShapeshiftForm == "Cat Form")
                ObjectManager.Player.LuaCall("CastSpellByName('Cat Form')");
        }

        void UpdateCurrentState()
        {
            var topState = botStates.Peek().GetType();
            if (topState != lastLoggedState)
            {
                Logger.LogStateTransition($"{lastLoggedState?.Name ?? "(none)"} -> {topState.Name}");
                lastLoggedState = topState;
            }

            // StuckState is a brief recovery substate; ignore it here so oscillating
            // between a state and StuckState does not reset the 5-minute stuck timer.
            if (topState != typeof(StuckState) && topState != currentState)
            {
                currentState = topState;
                currentStateStartTime = Environment.TickCount;
            }
        }

        void PopStackToBaseState()
        {
            while (botStates.Count > 1)
                botStates.Pop();

            Wait.RemoveAll();
        }
    }
}
