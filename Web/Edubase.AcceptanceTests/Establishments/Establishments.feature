Feature: Establishments

Scenario: Get an Establishment by name for a back office user
    Given a back office user is signed in
    When the user requests the Establishment named "The Starship Children's Centre"
    Then the Establishment Name is "The Starship Children's Centre"
    And the Establishment Type is "Children's centre"

Scenario: Get an Establishment by name without signing in
    Given a user is not signed in
    When the user requests the Establishment named "The Starship Children's Centre"
    Then the Establishment Name is "The Starship Children's Centre"
    And the Establishment Type is "Children's centre"

Scenario: Search for an Establishment name that does not exist
    Given a back office user is signed in
    When the user requests the Establishment named "Nonexistent GIAS acceptance test establishment"
    Then the Establishment is not found
