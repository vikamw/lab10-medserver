using System;
using System.Collections.Generic;

namespace Shared
{
     public class Request
    {
        public string Operation { get; set; } = string.Empty;
        public object? Data { get; set; }
    }

    public class Response
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public object? Data { get; set; }
    }

    public class Patient
    {
        public int Id { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public DateTime BirthDate { get; set; }
    }

    public class Doctor
    {
        public int Id { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Specialization { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
    }

    public class Service
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public string Description { get; set; } = string.Empty;
        public string Specialization { get; set; } = string.Empty;
    }

    public class Appointment
    {
        public int Id { get; set; }
        public int PatientId { get; set; }
        public int DoctorId { get; set; }
        public int ServiceId { get; set; }
        public DateTime Date { get; set; }
        public string Status { get; set; } = string.Empty;
        public string Diagnosis { get; set; } = string.Empty;
        public bool IsPaid { get; set; }
    }

    public class Payment
    {
        public int Id { get; set; }
        public int AppointmentId { get; set; }
        public decimal Amount { get; set; }
        public string Method { get; set; } = string.Empty;
        public bool IsSuccess { get; set; }
        public DateTime PaidAt { get; set; }
    }
        public class TimeRequest
    {
        public string RequestId { get; set; } = Guid.NewGuid().ToString();
        public DateTime ClientSendTime { get; set; }
    }
    public class TimeResponse
    {
        public string RequestId { get; set; } = string.Empty;
        public DateTime ServerTime { get; set; }
    }
        public class SyncStatus
    {
        public string PrimaryState { get; set; } = string.Empty;
        public string ReplicaState { get; set; } = string.Empty;
        public int PrimaryValue { get; set; }
        public int ReplicaValue { get; set; }
        public bool Consistent { get; set; }
    } 


    public enum NodeStatus { AVAILABLE, FAILED }
    public enum NodeRole { LEADER, FOLLOWER }

    public class NodeInfo
    {
        public int Id { get; set; }
        public NodeStatus Status { get; set; } = NodeStatus.AVAILABLE;
        public NodeRole Role { get; set; } = NodeRole.FOLLOWER;
        public DateTime LastHeartbeat { get; set; } = DateTime.UtcNow;
    }

    public class VoteResult
    {
        public int NodeId { get; set; }
        public bool Yes { get; set; }
        public string? Reason { get; set; }
    }

    public class ConsensusResult
    {
        public bool Achieved { get; set; }
        public int YesCount { get; set; }
        public int NoCount { get; set; }
        public int Majority { get; set; }
        public int TotalAvailable { get; set; }
        public string ProposedValue { get; set; } = string.Empty;
        public List<VoteResult> Votes { get; set; } = new();
    }
}