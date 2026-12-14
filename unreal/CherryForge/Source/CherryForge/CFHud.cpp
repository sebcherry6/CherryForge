#include "CFHud.h"
#include "CFFightDirector.h"
#include "Engine/Canvas.h"
#include "Engine/Engine.h"
#include "Engine/Font.h"
#include "EngineUtils.h"

namespace
{
	const FLinearColor Cream(1.f, 0.93f, 0.82f);
	const FLinearColor Ember(1.f, 0.42f, 0.05f);
	const FLinearColor Blood(0.75f, 0.03f, 0.02f);
	const FLinearColor Backing(0.f, 0.f, 0.f, 0.6f);
	const FLinearColor KiBlue(0.2f, 0.65f, 1.f);
	const FLinearColor Gold(1.f, 0.78f, 0.15f);

	float Fraction(int32 Value, int32 Most)
	{
		return Most > 0 ? FMath::Clamp(static_cast<float>(Value) / Most, 0.f, 1.f) : 0.f;
	}
}

void ACFHud::DrawHUD()
{
	Super::DrawHUD();
	if (Canvas == nullptr)
	{
		return;
	}
	Scale = Canvas->ClipY / 1080.f;

	if (!Director.IsValid())
	{
		for (TActorIterator<ACFFightDirector> It(GetWorld()); It; ++It)
		{
			Director = *It;
			break;
		}
	}
	if (!Director.IsValid())
	{
		return;
	}

	UFont* Big = GEngine->GetLargeFont();
	UFont* Small = GEngine->GetSmallFont();

	if (!Director->GetError().IsEmpty())
	{
		DrawCentred(TEXT("THE FIGHT DIDN'T START"), Canvas->ClipY * 0.4f, Blood, Big, 2.f);
		DrawCentred(Director->GetError(), Canvas->ClipY * 0.47f, Cream, Big, 1.f);
		return;
	}
	if (!Director->IsRunning())
	{
		return;
	}

	DrawPlayer(1);
	DrawPlayer(2);

	const CfMatchView& Match = Director->GetMatch();

	// the round clock between the bars
	DrawCentred(FString::Printf(TEXT("%02d"), FMath::Max(Match.timeLeft, 0)), 34.f * Scale, Cream, Big, 2.4f);

	// what the match is up to
	FString Call;
	FLinearColor CallColour = Cream;
	switch (Match.phase)
	{
	case CF_PHASE_ROUND_CALL:
		Call = FString::Printf(TEXT("ROUND %d"), Match.round);
		break;
	case CF_PHASE_FIGHT_CALL:
		Call = TEXT("FIGHT!");
		CallColour = Ember;
		break;
	case CF_PHASE_MATCH_OVER:
		if (Match.matchWinner == 1 || Match.matchWinner == 2)
		{
			Call = Director->GetFighterName(Match.matchWinner).ToUpper() + TEXT(" WINS");
			CallColour = Gold;
		}
		break;
	case CF_PHASE_MELTDOWN:
		Call = TEXT("MELTDOWN");
		CallColour = Blood;
		break;
	default:
		break;
	}
	if (!Call.IsEmpty())
	{
		DrawCentred(Call, Canvas->ClipY * 0.36f, CallColour, Big, 4.f);
	}

	// the big moments flash up and fade
	const float Age = Director->GetCalloutAge();
	if (Age < 1.3f && !Director->GetCallout().IsEmpty())
	{
		FLinearColor Colour = Ember;
		Colour.A = 1.f - FMath::Clamp((Age - 0.8f) / 0.5f, 0.f, 1.f);
		DrawCentred(Director->GetCallout(), Canvas->ClipY * 0.46f, Colour, Big, 3.f);
	}

	// controls, faintly, until it's second nature
	DrawCentred(TEXT("WASD move   U I O punch   J K L kick   H forge   (pad works too)"),
		Canvas->ClipY - 34.f * Scale, FLinearColor(1.f, 1.f, 1.f, 0.35f), Small, 1.2f);
}

void ACFHud::DrawPlayer(int32 Player)
{
	const CfFighterView& View = Director->GetFighter(Player);
	const CfMatchView& Match = Director->GetMatch();
	const bool bLeft = Player == 1;

	const float Width = Canvas->ClipX * 0.38f;
	const float Edge = Canvas->ClipX * 0.04f;
	const float X = bLeft ? Edge : Canvas->ClipX - Edge - Width;
	const float Top = 40.f * Scale;

	// life drains towards the clock, ki and power under it
	DrawBar(X, Top, Width, 30.f * Scale, Fraction(View.life, View.maxLife), !bLeft, Fraction(View.life, View.maxLife) > 0.3f ? Gold : Blood);
	const float KiWidth = Width * 0.7f;
	DrawBar(bLeft ? X : X + Width - KiWidth, Top + 36.f * Scale, KiWidth, 10.f * Scale, Fraction(View.ki, View.maxKi), !bLeft, KiBlue);

	// name under the bars, round wins as pips
	UFont* Font = GEngine->GetLargeFont();
	const FString Name = Director->GetFighterName(Player).ToUpper();
	float TextWidth = 0.f, TextHeight = 0.f;
	GetTextSize(Name, TextWidth, TextHeight, Font, 1.4f * Scale);
	const float NameY = Top + 52.f * Scale;
	DrawText(Name, Cream, bLeft ? X : X + Width - TextWidth, NameY, Font, 1.4f * Scale);

	const int32 Wins = bLeft ? Match.p1Wins : Match.p2Wins;
	for (int32 i = 0; i < 2; ++i)
	{
		const float Pip = 14.f * Scale;
		const float PipX = bLeft ? X + Width - (i + 1) * (Pip + 6.f * Scale) : X + i * (Pip + 6.f * Scale);
		DrawRect(Backing, PipX, NameY + 4.f * Scale, Pip, Pip);
		if (i < Wins)
		{
			DrawRect(Ember, PipX + 2.f * Scale, NameY + 6.f * Scale, Pip - 4.f * Scale, Pip - 4.f * Scale);
		}
	}

	// the super meter down in the corner
	const float PowerWidth = Canvas->ClipX * 0.22f;
	const float PowerX = bLeft ? Edge : Canvas->ClipX - Edge - PowerWidth;
	const float PowerY = Canvas->ClipY - 80.f * Scale;
	DrawBar(PowerX, PowerY, PowerWidth, 14.f * Scale, Fraction(View.power, View.maxPower), !bLeft, Ember);
	const FString Power = FString::Printf(TEXT("POWER %d"), View.power);
	GetTextSize(Power, TextWidth, TextHeight, Font, 1.f * Scale);
	DrawText(Power, Cream, bLeft ? PowerX : PowerX + PowerWidth - TextWidth, PowerY - TextHeight - 2.f * Scale, Font, 1.f * Scale);
}

void ACFHud::DrawBar(float X, float Y, float Width, float Height, float Full, bool bFromRight, const FLinearColor& Colour)
{
	const float Border = 2.f * Scale;
	DrawRect(Backing, X - Border, Y - Border, Width + Border * 2.f, Height + Border * 2.f);
	DrawRect(FLinearColor(0.12f, 0.02f, 0.02f, 0.9f), X, Y, Width, Height);
	const float Filled = Width * Full;
	DrawRect(Colour, bFromRight ? X + Width - Filled : X, Y, Filled, Height);
}

void ACFHud::DrawCentred(const FString& Text, float Y, const FLinearColor& Colour, UFont* Font, float TextScale)
{
	float Width = 0.f, Height = 0.f;
	GetTextSize(Text, Width, Height, Font, TextScale * Scale);
	const float X = (Canvas->ClipX - Width) * 0.5f;
	DrawText(Text, FLinearColor(0.f, 0.f, 0.f, Colour.A * 0.7f), X + 2.f * Scale, Y + 2.f * Scale, Font, TextScale * Scale);
	DrawText(Text, Colour, X, Y, Font, TextScale * Scale);
}
