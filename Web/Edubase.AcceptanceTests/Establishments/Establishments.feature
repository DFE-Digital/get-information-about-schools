Feature: Establishments

Scenario Outline: As a Gias user of user type <User Type>, search establishments where <Search By> matches <Search Value> when include open schools only is <Include Open Schools Only> 
    Given the Gias user is of type "<User Type>"
    And the Search By radio button "<Search By>" is selected
    And the value to search for is "<Search Value>"
    And Include Open Schools Only checkbox is "<Include Open Schools Only>"
    When the Search button is clicked
    Then the search returns <Number Of Matches Expected> matches

Examples:
    | User Type                         | Search By          | Search Value                   | Include Open Schools Only | Number Of Matches Expected |
    | Back Office                       | name               | The Starship Children's Centre | Checked                   |                          1 |
    | Back Office                       | name               | The Starship Children's Centre | Unchecked                 |                          1 |
    | Back Office                       | URN                |                          20001 | Checked                   |                          1 |
    | Back Office                       | URN                |                          20001 | Unchecked                 |                          1 |
    | Back Office                       | location           | CB23 8DY                       | Checked                   |                          7 |
    | Back Office                       | location           | CB23 8DY                       | Unchecked                 |                         31 |
    | Back Office                       | local authority    | Barking and Dagenham           | Checked                   |                        180 |
    | Back Office                       | local authority    | Barking and Dagenham           | Unchecked                 |                        417 |
    | Back Office                       | all establishments |                                | Checked                   |                      30725 |
    | Back Office                       | all establishments |                                | Unchecked                 |                      83171 |
    | IEBT                              | name               | The Starship Children's Centre | Checked                   |                          1 |
    | IEBT                              | name               | The Starship Children's Centre | Unchecked                 |                          1 |
    | IEBT                              | URN                |                          20001 | Checked                   |                          1 |
    | IEBT                              | URN                |                          20001 | Unchecked                 |                          1 |
    | IEBT                              | location           | CB23 8DY                       | Checked                   |                          7 |
    | IEBT                              | location           | CB23 8DY                       | Unchecked                 |                         15 |
    | IEBT                              | local authority    | Barking and Dagenham           | Checked                   |                        180 |
    | IEBT                              | local authority    | Barking and Dagenham           | Unchecked                 |                        278 |
    | IEBT                              | all establishments |                                | Checked                   |                      30725 |
    | IEBT                              | all establishments |                                | Unchecked                 |                      51010 |
    | Academies Operations and Strategy | name               | The Starship Children's Centre | Checked                   |                          1 |
    | Academies Operations and Strategy | name               | The Starship Children's Centre | Unchecked                 |                          1 |
    | Academies Operations and Strategy | URN                |                          20001 | Checked                   |                          1 |
    | Academies Operations and Strategy | URN                |                          20001 | Unchecked                 |                          1 |
    | Academies Operations and Strategy | location           | CB23 8DY                       | Checked                   |                          7 |
    | Academies Operations and Strategy | location           | CB23 8DY                       | Unchecked                 |                         15 |
    | Academies Operations and Strategy | local authority    | Barking and Dagenham           | Checked                   |                        180 |
    | Academies Operations and Strategy | local authority    | Barking and Dagenham           | Unchecked                 |                        342 |
    | Academies Operations and Strategy | all establishments |                                | Checked                   |                      30725 |
    | Academies Operations and Strategy | all establishments |                                | Unchecked                 |                      52154 |
    | Anonymous                         | name               | The Starship Children's Centre | Checked                   |                          1 |
    | Anonymous                         | name               | The Starship Children's Centre | Unchecked                 |                          1 |
    | Anonymous                         | URN                |                          20001 | Checked                   |                          1 |
    | Anonymous                         | URN                |                          20001 | Unchecked                 |                          1 |
    | Anonymous                         | location           | CB23 8DY                       | Checked                   |                          7 |
    | Anonymous                         | location           | CB23 8DY                       | Unchecked                 |                         15 |
    | Anonymous                         | local authority    | Barking and Dagenham           | Checked                   |                        180 |
    | Anonymous                         | local authority    | Barking and Dagenham           | Unchecked                 |                        265 |
    | Anonymous                         | all establishments |                                | Checked                   |                      30725 |
    | Anonymous                         | all establishments |                                | Unchecked                 |                      50574 |

Scenario Outline: As a Gias user of user type <User Type>, search for non-existent establishments where <Search By> matches <Search Value> when include open schools only is <Include Open Schools Only> 
    Given the Gias user is of type "<User Type>"
    And the Search By radio button "<Search By>" is selected
    And the value to search for is "<Search Value>"
    And Include Open Schools Only checkbox is "<Include Open Schools Only>"
    When the Search button is clicked
    Then the search returns <Number Of Matches Expected> matches

Examples:
    | User Type                         | Search By | Search Value                                   | Include Open Schools Only | Number Of Matches Expected |
    | Back Office                       | name      | Nonexistent GIAS acceptance test establishment | Checked                   |                          0 |
    | Back Office                       | name      | Nonexistent GIAS acceptance test establishment | Unchecked                 |                          0 |
    | Back Office                       | URN       |                                         999999 | Checked                   |                          0 |
    | Back Office                       | URN       |                                         999999 | Unchecked                 |                          0 |
    | Back Office                       | location  | ZZ99 9ZZ                                       | Checked                   |                          0 |
    | Back Office                       | location  | ZZ99 9ZZ                                       | Unchecked                 |                          0 |
    | IEBT                              | name      | Nonexistent GIAS acceptance test establishment | Checked                   |                          0 |
    | IEBT                              | name      | Nonexistent GIAS acceptance test establishment | Unchecked                 |                          0 |
    | IEBT                              | URN       |                                         999999 | Checked                   |                          0 |
    | IEBT                              | URN       |                                         999999 | Unchecked                 |                          0 |
    | IEBT                              | location  | ZZ99 9ZZ                                       | Checked                   |                          0 |
    | IEBT                              | location  | ZZ99 9ZZ                                       | Unchecked                 |                          0 |
    | Academies Operations and Strategy | name      | Nonexistent GIAS acceptance test establishment | Checked                   |                          0 |
    | Academies Operations and Strategy | name      | Nonexistent GIAS acceptance test establishment | Unchecked                 |                          0 |
    | Academies Operations and Strategy | URN       |                                         999999 | Checked                   |                          0 |
    | Academies Operations and Strategy | URN       |                                         999999 | Unchecked                 |                          0 |
    | Academies Operations and Strategy | location  | ZZ99 9ZZ                                       | Checked                   |                          0 |
    | Academies Operations and Strategy | location  | ZZ99 9ZZ                                       | Unchecked                 |                          0 |
    | Anonymous                         | name      | Nonexistent GIAS acceptance test establishment | Checked                   |                          0 |
    | Anonymous                         | name      | Nonexistent GIAS acceptance test establishment | Unchecked                 |                          0 |
    | Anonymous                         | URN       |                                         999999 | Checked                   |                          0 |
    | Anonymous                         | URN       |                                         999999 | Unchecked                 |                          0 |
    | Anonymous                         | location  | ZZ99 9ZZ                                       | Checked                   |                          0 |
    | Anonymous                         | location  | ZZ99 9ZZ                                       | Unchecked                 |                          0 |
