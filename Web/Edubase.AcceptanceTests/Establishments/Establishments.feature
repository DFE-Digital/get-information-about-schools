Feature: Establishments

################# No user signed in

Scenario: Without signing in search for an Establishment by name that does exist
    Given a user is not signed in
    When the user searches for the Establishment named "The Starship Children's Centre"
    Then the Establishment Name is "The Starship Children's Centre"
    And the Establishment Type is "Children's centre"

Scenario: Without signing in search for an Establishment by name that does not exist 
    Given a user is not signed in
    When the user searches for the Establishment named "Nonexistent GIAS acceptance test establishment"
    Then the Establishment is not found

################# Back office user signed in

Scenario: As a back office user search for an Establishment by name that does exist
    Given a back office user is signed in
    When the user searches for the Establishment named "The Starship Children's Centre"
    Then the Establishment Name is "The Starship Children's Centre"
    And the Establishment Type is "Children's centre"

Scenario: As a back office user search for an Establishment by name that does not exist
    Given a back office user is signed in
    When the user searches for the Establishment named "Nonexistent GIAS acceptance test establishment"
    Then the Establishment is not found

################# Restricted user signed in

Scenario: As an Academies Operations and Strategy user search for an existing Establishment that this user cannot read
    Given an Academies Operations and Strategy user is signed in
    When the user immediately searches for the open Establishment named "The Starship Children's Centre"
    Then the Establishment is not found

################# IEBT user signed in

Scenario: As an IEBT user search for an Establishment by name that does not exist
    Given an IEBT user is signed in
    When the user searches for the Establishment named "Nonexistent GIAS acceptance test establishment"
    Then the Establishment is not found
