namespace WindowsBuddy.BuddyCapsule.Activity;

public enum ActivityPriority
{
	P0_Critical = 0,
	P1_Media = 1,
	P1_UserPersistent = P1_Media,
	P2_Timer = 2,
	P2_TransientImportant = P2_Timer,
	P3_Transient = 3,
	P3_MinorFeedback = P3_Transient,
	P4_Ambient = 4,
	P4_Resting = P4_Ambient,
	P5_Companion = 5
}
