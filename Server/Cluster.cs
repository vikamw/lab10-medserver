using System;
using System.Collections.Generic;
using System.Linq;
using Shared;

namespace Server
{
    public class ClusterNode
    {
        public int Id { get; }
        public NodeStatus Status { get; set; } = NodeStatus.AVAILABLE;
        public NodeRole Role { get; set; } = NodeRole.FOLLOWER;
        public DateTime LastHeartbeat { get; set; } = DateTime.UtcNow;
        public bool VotesYes { get; set; } = true;

        public ClusterNode(int id) { Id = id; }

        public bool IsAvailable => Status == NodeStatus.AVAILABLE;

        public void Reset()
        {
            Status = NodeStatus.AVAILABLE;
            Role = NodeRole.FOLLOWER;
            LastHeartbeat = DateTime.UtcNow;
            VotesYes = true;
        }
    }

    public static class Cluster
    {
        private static readonly object _lock = new object();
        public static Dictionary<int, ClusterNode> Nodes { get; } = new();

        public static int TotalNodes => 5;
        public static int Majority => TotalNodes / 2 + 1;

        static Cluster()
        {
            for (int i = 1; i <= TotalNodes; i++)
                Nodes[i] = new ClusterNode(i);
        }

       public static void ResetAll(Action<string> log)
            {
                lock (_lock)
                {
                    log("════════ CLUSTER RESET ════════");
                    foreach (var n in Nodes.Values)
                    {
                        n.Reset();       // Status=AVAILABLE, Role=FOLLOWER, VotesYes=true
                        log($"  Node {n.Id} → {n.Status} | Role: {n.Role}");
                    }
                    log($"  Всего узлов: {TotalNodes}, Majority = {Majority}");
                    log("  Текущий LEADER: нет (нужен ElectLeader)");
                
                }
            }
        public static ClusterNode? GetLeader() =>
            Nodes.Values.FirstOrDefault(n => n.Role == NodeRole.LEADER && n.IsAvailable);

        public static List<ClusterNode> AvailableNodes() =>
            Nodes.Values.Where(n => n.IsAvailable).OrderBy(n => n.Id).ToList();

        //  ВЫБОР ЛИДЕРА
        public static ClusterNode? ElectLeader(Action<string> log)
        {
            lock (_lock)
            {
                log("  ELECTION STARTED");
                foreach (var n in Nodes.Values.OrderBy(n => n.Id))
                    log($"  Node {n.Id}: {n.Status,-9} | Role: {n.Role}");

                foreach (var n in Nodes.Values) n.Role = NodeRole.FOLLOWER;

                var leader = Nodes.Values
                    .Where(n => n.IsAvailable)
                    .OrderByDescending(n => n.Id)
                    .FirstOrDefault();

                if (leader == null)
                {
                    log("  RESULT: NO LEADER — все узлы FAILED");
                   
                    return null;
                }

                leader.Role = NodeRole.LEADER;
                log($"  RESULT: Node {leader.Id} elected as LEADER");
               
                return leader;
            }
        }
        
        //  HEARTBEAT — с таймаутом        
        public static void RunHeartbeat(Action<string> log, int timeoutMs = 1500)
        {
            lock (_lock)
            {
               
                log($"  HEARTBEAT ROUND (timeout = {timeoutMs} ms)");
                foreach (var n in Nodes.Values.OrderBy(n => n.Id))
                {
                    if (!n.IsAvailable)
                    {
                        log($"  Node {n.Id} → HEARTBEAT? → NO RESPONSE (already FAILED)");
                        continue;
                    }

                    var elapsed = (DateTime.UtcNow - n.LastHeartbeat).TotalMilliseconds;
                    if (elapsed > timeoutMs)
                    {
                        bool wasLeader = n.Role == NodeRole.LEADER;
                        n.Status = NodeStatus.FAILED;
                        n.Role = NodeRole.FOLLOWER;
                        log($"  Node {n.Id} → HEARTBEAT TIMEOUT ({elapsed:F0} ms)");
                        log($"  Node {n.Id} → FAILED" + (wasLeader ? " (был LEADER)" : ""));
                    }
                    else
                    {
                        n.LastHeartbeat = DateTime.UtcNow;
                        log($"  Node {n.Id} → ALIVE (Role: {n.Role})");
                    }
                }
            }
        }
       public static void FailNode(int id, Action<string> log)
        {
            lock (_lock)
            {
                if (!Nodes.TryGetValue(id, out var n)) { log($"  Node {id} not found"); return; }
                if (!n.IsAvailable) { log($"  Node {id} already FAILED"); return; }

                bool wasLeader = n.Role == NodeRole.LEADER;
                n.Status = NodeStatus.FAILED;
                if (wasLeader) n.Role = NodeRole.FOLLOWER;

                log($"  Node {id} → FAILED" + (wasLeader ? " (был LEADER)" : ""));
                log($"  Доступных узлов: {AvailableNodes().Count} / {TotalNodes}");

                if (wasLeader)
                {
                    log("  ЛИДЕР ОТКАЗАЛ → АВТОМАТИЧЕСКИЙ ПОВТОРНЫЙ ВЫБОР");

                    // сброс ролей у всех
                    foreach (var other in Nodes.Values) other.Role = NodeRole.FOLLOWER;

                    var newLeader = Nodes.Values
                        .Where(x => x.IsAvailable)
                        .OrderByDescending(x => x.Id)
                        .FirstOrDefault();

                    if (newLeader == null)
                    {
                        log("  RESULT: NO LEADER — все узлы FAILED");
                    }
                    else
                    {
                        newLeader.Role = NodeRole.LEADER;
                        log($"  RESULT: Node {newLeader.Id} elected as LEADER (авто)");
                    }
                }
            
            }
        }
public static void RecoverNode(int id, Action<string> log)
{
    lock (_lock)
    {
        if (!Nodes.TryGetValue(id, out var n)) return;
        n.Status = NodeStatus.AVAILABLE;
        n.Role = NodeRole.FOLLOWER;    
        n.LastHeartbeat = DateTime.UtcNow;
        n.VotesYes = true;

       
        log($"  Node {id} → AVAILABLE (Role: FOLLOWER)");
        log($"  Доступных узлов: {AvailableNodes().Count} / {TotalNodes}");
        log($"  Текущий LEADER: {(GetLeader()?.Id.ToString() ?? "нет")}");
       
    }
}
        //  ГОЛОСОВАНИЕ 
        public static ConsensusResult Vote(int leaderId, string proposedValue, Action<string> log)
        {
            lock (_lock)
            {
                var result = new ConsensusResult
                {
                    ProposedValue = proposedValue,
                    Majority = Majority,
                    TotalAvailable = AvailableNodes().Count
                };

               
                log($"  VOTING STARTED");
                log($"  Leader Node {leaderId} → PROPOSE: {proposedValue}");
                log($"  Доступно узлов: {result.TotalAvailable} / {TotalNodes}, Majority = {Majority}");
               

                foreach (var n in Nodes.Values.OrderBy(n => n.Id))
                {
                    if (!n.IsAvailable)
                    {
                        log($"  Node {n.Id} → NO RESPONSE (FAILED)");
                        result.Votes.Add(new VoteResult { NodeId = n.Id, Yes = false, Reason = "FAILED" });
                        continue;
                    }

                    bool yes = n.VotesYes;
                    result.Votes.Add(new VoteResult { NodeId = n.Id, Yes = yes });
                    if (yes) result.YesCount++;
                    else     result.NoCount++;

                    log($"  Node {n.Id} → {(yes ? "YES" : "NO")}");
                }

               
                log($"  YES = {result.YesCount} | NO = {result.NoCount} | NO RESPONSE = {TotalNodes - result.TotalAvailable}");
                log($"  Majority = {result.Majority}");
                result.Achieved = result.YesCount >= result.Majority;
                log(result.Achieved
                    ? "  CONSENSUS ACHIEVED"
                    : "  CONSENSUS NOT ACHIEVED (нет большинства)");
               
                return result;
            }
        }

        public static void SetVote(int nodeId, bool yes, Action<string> log)
        {
            lock (_lock)
            {
                if (Nodes.TryGetValue(nodeId, out var n))
                {
                    n.VotesYes = yes;
                    log($"  Node {nodeId} → будет голосовать {(yes ? "YES" : "NO")} в следующий раз");
                }
            }
        }
    }
}