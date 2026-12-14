#pragma once

#include "CoreMinimal.h"
#include "GameFramework/HUD.h"
#include "CFHud.generated.h"

class ACFFightDirector;
class UFont;

// The fight's bars, clock and calls, drawn straight onto the screen. Plain on purpose - it'll be replaced
// by a proper UMG HUD in the WebCherry style once the fight looks right.
UCLASS()
class CHERRYFORGE_API ACFHud : public AHUD
{
	GENERATED_BODY()

public:
	virtual void DrawHUD() override;

private:
	TWeakObjectPtr<ACFFightDirector> Director;
	float Scale = 1.f;

	void DrawBar(float X, float Y, float Width, float Height, float Full, bool bFromRight, const FLinearColor& Colour);
	void DrawCentred(const FString& Text, float Y, const FLinearColor& Colour, UFont* Font, float TextScale);
	void DrawPlayer(int32 Player);
};
